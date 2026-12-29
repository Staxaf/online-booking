using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for applying promo codes during booking creation (KAN-98).
/// </summary>
public class BookingCreationPromoCodeApiTests : IntegrationTestBase
{
    public BookingCreationPromoCodeApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(HttpClient Guest, int HouseId, HttpClient Admin)> SeedAsync(
        CustomWebApplicationFactory factory,
        string promoCode = "SUMMER10",
        string discountType = "Percentage",
        decimal discountValue = 10m,
        int maxUsageCount = 100,
        int? maxUsagePerUser = null,
        bool isActive = true)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Promo House", basePrice: 100m);
        var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var admin = await CreateAdminClientAsync(factory);

        var created = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = promoCode,
            discountType,
            discountValue,
            validFrom = "2026-01-01",
            validTo = "2030-12-31",
            maxUsageCount,
            maxUsagePerUser,
            isActive,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        return (guest, houseId, admin);
    }

    private static Task<HttpResponseMessage> BookAsync(HttpClient guest, int houseId, string? promoCode = null) =>
        guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-07-10",
            checkOut = "2027-07-14", // four nights at 100 = 400 base
            promoCode,
        });

    [Fact]
    public async Task Create_WithAValidPercentageCode_StoresBaseDiscountAndFinalTotal()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId, _) = await SeedAsync(factory, "SUMMER10", "Percentage", 10m);

        var response = await BookAsync(guest, houseId, "summer10");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("SUMMER10", body.RootElement.GetProperty("promoCode").GetString());
        Assert.Equal(400m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(40m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(360m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Create_WithAValidFixedCode_StoresTheDiscountedTotal()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId, _) = await SeedAsync(factory, "FLAT50", "Fixed", 50m);

        var response = await BookAsync(guest, houseId, "FLAT50");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(400m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(50m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(350m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Create_LinksTheBookingToThePromoCodeRecord()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId, admin) = await SeedAsync(factory);

        var created = await ReadJsonAsync(await BookAsync(guest, houseId, "SUMMER10"));
        var promoCodeId = (await ReadJsonAsync(
            await admin.GetAsync("/api/promo-codes"))).RootElement.GetProperty("items")[0].GetProperty("id").GetInt32();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var booking = await db.Bookings.FirstAsync(booking => booking.Id == created.RootElement.GetProperty("id").GetInt32());
        Assert.Equal(promoCodeId, booking.PromoCodeId);
        Assert.Equal("SUMMER10", booking.PromoCode);
    }

    [Fact]
    public async Task Create_WithAnUnknownCode_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId, _) = await SeedAsync(factory);

        var response = await BookAsync(guest, houseId, "NOPE");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not found", body.RootElement.GetProperty("errors").GetProperty("promoCode")[0].GetString());
    }

    [Fact]
    public async Task Create_WithAnInactiveCode_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId, _) = await SeedAsync(factory, isActive: false);

        var response = await BookAsync(guest, houseId, "SUMMER10");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("inactive", body.RootElement.GetProperty("errors").GetProperty("promoCode")[0].GetString());
    }

    [Fact]
    public async Task Create_WithAnExpiredCode_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 100m);
        var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var admin = await CreateAdminClientAsync(factory);
        var created = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "OLDCODE",
            discountType = "Percentage",
            discountValue = 10m,
            validFrom = "2020-01-01",
            validTo = "2020-12-31",
            maxUsageCount = 100,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var response = await BookAsync(guest, houseId, "OLDCODE");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("expired", body.RootElement.GetProperty("errors").GetProperty("promoCode")[0].GetString());
    }

    [Fact]
    public async Task Create_WithAnExhaustedCode_IsRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId, _) = await SeedAsync(factory, maxUsageCount: 1);

        var first = await BookAsync(guest, houseId, "SUMMER10");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        // The single usage is held by the first booking; a second booking of the same house
        // on different dates with the same code is rejected.
        var second = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-08-10",
            checkOut = "2027-08-14",
            promoCode = "SUMMER10",
        });

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.Contains("usage limit", body.RootElement.GetProperty("errors").GetProperty("promoCode")[0].GetString());
    }

    [Fact]
    public async Task Create_WithoutAPromoCode_KeepsTheCurrentBehavior()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 100m);
        var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");

        var response = await BookAsync(guest, houseId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("promoCode").ValueKind);
        Assert.Equal(400m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(0m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(400m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Create_WithAPromoCodeOnASpecialPriceStay_DiscountsTheRealTotal()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 100m);
        // Two nights at a special rate of 200.
        var special = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            new { startDate = "2027-07-10", endDate = "2027-07-11", price = 200m });
        Assert.True(special.IsSuccessStatusCode);

        var admin = await CreateAdminClientAsync(factory);
        await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code = "TENSPECIAL",
            discountType = "Percentage",
            discountValue = 10m,
            validFrom = "2026-01-01",
            validTo = "2030-12-31",
            maxUsageCount = 100,
        });

        var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var response = await BookAsync(guest, houseId, "TENSPECIAL");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        // 2 * 200 + 2 * 100 = 600 base; 10% off = 60 discount; 540 final.
        Assert.Equal(600m, body.RootElement.GetProperty("baseTotalPrice").GetDecimal());
        Assert.Equal(60m, body.RootElement.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(540m, body.RootElement.GetProperty("totalPrice").GetDecimal());
    }
}
