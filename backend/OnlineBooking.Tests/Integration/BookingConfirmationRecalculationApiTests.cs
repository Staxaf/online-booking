using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the price recalculation that runs before booking confirmation (KAN-69).
/// </summary>
public class BookingConfirmationRecalculationApiTests : IntegrationTestBase
{
    public BookingConfirmationRecalculationApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(HttpClient Owner, HttpClient Guest, int HouseId, int BookingId)> SeedPendingBookingAsync(
        CustomWebApplicationFactory factory,
        string? promoCode = null,
        decimal basePrice = 100m)
    {
        var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: basePrice);

        if (promoCode is not null)
        {
            var admin = await CreateAdminClientAsync(factory);
            var created = await admin.PostAsJsonAsync("/api/promo-codes", new
            {
                code = promoCode,
                discountType = promoCode.StartsWith("PCT") ? "Percentage" : "Fixed",
                discountValue = promoCode.StartsWith("PCT") ? 10m : 50m,
                validFrom = "2026-01-01",
                validTo = "2030-12-31",
                maxUsageCount = 100,
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var booking = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-08-10",
            checkOut = "2027-08-14", // four nights
            promoCode,
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
        var bookingId = (await ReadJsonAsync(booking)).RootElement.GetProperty("id").GetInt32();

        return (owner, guest, houseId, bookingId);
    }

    [Fact]
    public async Task Confirmation_RecalculatesTheTotalFromTheCurrentBasePrice()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId, bookingId) = await SeedPendingBookingAsync(factory);

        // Created at 100 per night: 400 total. The owner then raises the base price.
        var update = await owner.PutAsJsonAsync($"/api/houses/{houseId}", new { basePrice = 150m });
        Assert.True(update.IsSuccessStatusCode);

        var confirmation = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var body = await ReadJsonAsync(confirmation);
        Assert.Equal(600m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(0m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(600m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Confirmation_IncludesSpecialPricesAddedAfterCreation()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId, bookingId) = await SeedPendingBookingAsync(factory);

        // Two of the four nights get a special rate of 200 after the booking was created.
        var special = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            new { startDate = "2027-08-10", endDate = "2027-08-11", price = 200m });
        Assert.True(special.IsSuccessStatusCode);

        var confirmation = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var body = await ReadJsonAsync(confirmation);
        // 2 * 200 + 2 * 100 = 600 instead of the 400 stored at creation.
        Assert.Equal(600m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(600m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Confirmation_ReappliesThePercentageDiscountOnTheNewBase()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId, bookingId) = await SeedPendingBookingAsync(factory, promoCode: "PCT10");

        // Created at 400 base with 10% off (360 final). The owner then raises the price.
        var update = await owner.PutAsJsonAsync($"/api/houses/{houseId}", new { basePrice = 150m });
        Assert.True(update.IsSuccessStatusCode);

        var confirmation = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var body = await ReadJsonAsync(confirmation);
        // New base 600; the stored 10% code is re-applied: discount 60, final 540.
        Assert.Equal(600m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(60m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(540m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Confirmation_ReappliesTheFixedDiscountOnTheNewBase()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId, bookingId) = await SeedPendingBookingAsync(factory, promoCode: "FLAT50");

        var update = await owner.PutAsJsonAsync($"/api/houses/{houseId}", new { basePrice = 150m });
        Assert.True(update.IsSuccessStatusCode);

        var confirmation = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var body = await ReadJsonAsync(confirmation);
        Assert.Equal(600m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(50m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(550m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Confirmation_WithoutPriceChanges_KeepsTheStoredAmounts()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, _, _, bookingId) = await SeedPendingBookingAsync(factory, promoCode: "FLAT50");

        var confirmation = await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var body = await ReadJsonAsync(confirmation);
        Assert.Equal(400m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(50m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(350m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Confirmation_RecalculatedAmountsAreVisibleToGuestAndOwner()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId, bookingId) = await SeedPendingBookingAsync(factory);

        var update = await owner.PutAsJsonAsync($"/api/houses/{houseId}", new { basePrice = 150m });
        Assert.True(update.IsSuccessStatusCode);
        await owner.PostAsync($"/api/bookings/{bookingId}/confirm", content: null);

        var asGuest = await ReadJsonAsync(await guest.GetAsync($"/api/bookings/{bookingId}"));
        var asOwner = await ReadJsonAsync(await owner.GetAsync($"/api/bookings/{bookingId}"));

        Assert.Equal(600m, asGuest.RootElement.GetProperty("totalPrice").GetDecimal());
        Assert.Equal(600m, asOwner.RootElement.GetProperty("totalPrice").GetDecimal());
        Assert.Equal("Confirmed", asOwner.RootElement.GetProperty("status").GetString());
    }
}
