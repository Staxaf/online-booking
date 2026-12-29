using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking creation API: authenticated users book a free period, the total cost
/// is calculated and stored at the moment of creation, and the booking starts as pending.
/// </summary>
public class BookingCreationApiTests : IntegrationTestBase
{
    public BookingCreationApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    [Fact]
    public async Task Create_ValidRequest_Returns201WithPendingBookingAndCalculatedTotal()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"), basePrice: 95.5m);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 2,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);

        Assert.Equal("Pending", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("guests").GetInt32());
        Assert.Equal(Iso(Today.AddDays(10)), body.RootElement.GetProperty("checkIn").GetString());
        Assert.Equal(Iso(Today.AddDays(13)), body.RootElement.GetProperty("checkOut").GetString());

        // 3 nights x 95.50 = 286.50; no discount until promo codes exist.
        Assert.Equal(286.50m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(0m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(286.50m, body.RootElement.GetProperty("totalPrice").GetDecimal());
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("promoCode").ValueKind);

        var house = body.RootElement.GetProperty("house");
        Assert.Equal(houseId, house.GetProperty("id").GetInt32());
        var guestInfo = body.RootElement.GetProperty("guest");
        Assert.True(guestInfo.GetProperty("name").GetString()!.Length > 0);
    }

    [Fact]
    public async Task Create_WithSpecialPrices_TotalUsesEffectivePrices()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner, basePrice: 100m);

        // One special night at 150 during the stay.
        var special = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices", new
        {
            startDate = Iso(Today.AddDays(11)),
            endDate = Iso(Today.AddDays(11)),
            price = 150m,
        });
        Assert.True(special.IsSuccessStatusCode);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);

        // 100 + 150 + 100 = 350.
        Assert.Equal(350m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Create_WithPromoCode_StoredWithTheBooking()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        // The code must exist and be usable: the creation flow validates it.
        var admin = await CreateAdminClientAsync(Factory);
        var code = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "SAVE10",
            discountType = "Percentage",
            discountValue = 10m,
            validFrom = "2026-01-01",
            validTo = "2030-12-31",
            maxUsageCount = 100,
        });
        Assert.Equal(HttpStatusCode.Created, code.StatusCode);

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 1,
            promoCode = "  save10  ",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);

        // The code is stored canonical (trimmed, upper-cased) with its discount applied.
        Assert.Equal("SAVE10", body.RootElement.GetProperty("promoCode").GetString());
        var baseTotal = body.RootElement.GetProperty("baseTotalPrice").GetDecimal();
        Assert.Equal(Math.Round(baseTotal * 0.10m, 2), body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(baseTotal - body.RootElement.GetProperty("discountAmount").GetDecimal(),
            body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Create_Unauthenticated_Returns401()
    {
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var response = await Client.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_UnknownHouse_Returns404()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = 999999,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_UnavailablePeriod_Returns409AndDoesNotSave()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Confirmed, Today.AddDays(10), Today.AddDays(15)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = house.Id,
            checkIn = Iso(Today.AddDays(12)),
            checkOut = Iso(Today.AddDays(18)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not available", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);

        // Only the seeded booking exists; the rejected request saved nothing.
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Bookings.CountAsync(booking => booking.HouseId == house.Id));
        }
    }

    [Fact]
    public async Task Create_FreeDateAdjacentToExistingBooking_Succeeds()
    {
        // Check-in on the check-out day of the confirmed booking is allowed.
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Confirmed, Today.AddDays(10), Today.AddDays(14)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = house.Id,
            checkIn = Iso(Today.AddDays(14)),
            checkOut = Iso(Today.AddDays(16)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_CheckOutNotAfterCheckIn_Returns400()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(10)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.GetProperty("checkOut").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_CheckInInThePast_Returns400()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(-5)),
            checkOut = Iso(Today.AddDays(2)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_MissingFields_Returns400WithFieldErrors()
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.GetProperty("houseId").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("checkIn").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("checkOut").GetArrayLength() > 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task Create_InvalidGuestCount_Returns400(int guests)
    {
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("guests").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_BookedByOwnerAccount_IsAllowedForAnyAuthenticatedUser()
    {
        // Any authenticated account may book, including owners booking other owners' houses.
        var ownerClient = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(await CreateAuthenticatedClientAsync(Factory, "Owner"));

        var response = await ownerClient.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task DeleteHouse_WithActiveBooking_Returns409()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var houseId = await CreateHouseAsync(owner);

        var booking = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        var deletion = await owner.DeleteAsync($"/api/houses/{houseId}");
        Assert.Equal(HttpStatusCode.Conflict, deletion.StatusCode);

        // Once the booking is cancelled (its dates are free again), the house can be deleted.
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.Bookings.SingleAsync(b => b.HouseId == houseId);
            stored.Status = BookingStatus.Cancelled;
            await db.SaveChangesAsync();
        }

        deletion = await owner.DeleteAsync($"/api/houses/{houseId}");
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);
    }
}
