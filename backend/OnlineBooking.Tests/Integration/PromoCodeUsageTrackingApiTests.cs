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
/// API tests for promo code usage tracking and limits (KAN-99).
/// </summary>
public class PromoCodeUsageTrackingApiTests : IntegrationTestBase
{
    public PromoCodeUsageTrackingApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(HttpClient Guest, int HouseId)> SeedHouseAndCodeAsync(
        CustomWebApplicationFactory factory,
        string code = "TRACKED",
        int maxUsageCount = 10,
        int? maxUsagePerUser = null)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 100m);
        var admin = await CreateAdminClientAsync(factory);
        var created = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code,
            discountType = "Percentage",
            discountValue = 10m,
            validFrom = "2026-01-01",
            validTo = "2030-12-31",
            maxUsageCount,
            maxUsagePerUser,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        return (guest, houseId);
    }

    private static async Task<List<PromoCodeUsage>> GetUsagesAsync(
        CustomWebApplicationFactory factory, string code)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.PromoCodeUsages
            .Include(usage => usage.PromoCode)
            .Where(usage => usage.PromoCode.Code == code)
            .ToListAsync();
    }

    private static async Task<int> GetUserIdAsync(CustomWebApplicationFactory factory, string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(user => user.Email == email);
        return user.Id;
    }

    [Fact]
    public async Task Creation_RecordsAUsageLinkingCodeBookingAndUser()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId) = await SeedHouseAndCodeAsync(factory);
        var (guestWithEmail, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var booking = await guestWithEmail.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-08-10",
            checkOut = "2027-08-14",
            promoCode = "TRACKED",
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
        var bookingId = (await ReadJsonAsync(booking)).RootElement.GetProperty("id").GetInt32();

        var usages = await GetUsagesAsync(factory, "TRACKED");
        var usage = Assert.Single(usages);
        Assert.Equal(bookingId, usage.BookingId);
        Assert.Equal(await GetUserIdAsync(factory, email), usage.UserId);
        Assert.Null(usage.ReleasedAt);
        Assert.True(usage.ReservedAt <= DateTime.UtcNow);
    }

    [Fact]
    public async Task Creation_WithoutAPromoCode_RecordsNoUsage()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId) = await SeedHouseAndCodeAsync(factory);

        var booking = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-08-10",
            checkOut = "2027-08-14",
        });
        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

        Assert.Empty(await GetUsagesAsync(factory, "TRACKED"));
    }

    [Fact]
    public async Task Creation_EnforcesTheMaximumTotalUsageCount()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, houseId) = await SeedHouseAndCodeAsync(factory, "LIMIT2", maxUsageCount: 2);

        var first = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-10", checkOut = "2027-08-12", promoCode = "LIMIT2",
        });
        var second = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-14", checkOut = "2027-08-16", promoCode = "LIMIT2",
        });
        var third = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-18", checkOut = "2027-08-20", promoCode = "LIMIT2",
        });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, third.StatusCode);
        var body = await ReadJsonAsync(third);
        Assert.Contains("usage limit",
            body.RootElement.GetProperty("errors").GetProperty("promoCode")[0].GetString());
    }

    [Fact]
    public async Task Creation_EnforcesThePerUserUsageLimit()
    {
        using var factory = new CustomWebApplicationFactory();
        var (_, houseId) = await SeedHouseAndCodeAsync(factory, "PERUSER1", maxUsageCount: 10, maxUsagePerUser: 1);

        var (firstGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var (secondGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var firstBooking = await firstGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-10", checkOut = "2027-08-12", promoCode = "PERUSER1",
        });
        var secondBookingSameUser = await firstGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-14", checkOut = "2027-08-16", promoCode = "PERUSER1",
        });
        var otherUserBooking = await secondGuest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-18", checkOut = "2027-08-20", promoCode = "PERUSER1",
        });

        Assert.Equal(HttpStatusCode.Created, firstBooking.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, secondBookingSameUser.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherUserBooking.StatusCode);
    }

}
