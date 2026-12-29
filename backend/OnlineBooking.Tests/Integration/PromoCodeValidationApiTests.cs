using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the promo code validation endpoint (KAN-96).
/// </summary>
public class PromoCodeValidationApiTests : IntegrationTestBase
{
    public PromoCodeValidationApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task CreatePromoCodeAsync(
        HttpClient admin,
        string code,
        string discountType = "Percentage",
        decimal discountValue = 10m,
        string? validFrom = null,
        string? validTo = null,
        int maxUsageCount = 100,
        int? maxUsagePerUser = null,
        bool isActive = true)
    {
        var response = await admin.PostAsJsonAsync("/api/promo-codes", new
        {
            code,
            discountType,
            discountValue,
            validFrom = validFrom ?? "2026-01-01",
            validTo = validTo ?? "2030-12-31",
            maxUsageCount,
            maxUsagePerUser,
            isActive,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Validate_UsableCode_ReturnsTheDiscountDetails()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "SUMMER10");

        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "summer10" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("SUMMER10", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("Percentage", body.RootElement.GetProperty("discountType").GetString());
        Assert.Equal(10m, body.RootElement.GetProperty("discountValue").GetDecimal());
    }

    [Fact]
    public async Task Validate_UnknownCode_Returns404()
    {
        using var factory = new CustomWebApplicationFactory();
        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "NOPE" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not found", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Validate_InactiveCode_Returns400WithReason()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "SLEEPING", isActive: false);

        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "SLEEPING" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("inactive", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Validate_NotStartedCode_Returns400WithReason()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "FUTURECODE", validFrom: "2099-01-01", validTo: "2099-12-31");

        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "FUTURECODE" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not active yet", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Validate_ExpiredCode_Returns400WithReason()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "OLDCODE", validFrom: "2020-01-01", validTo: "2020-12-31");

        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "OLDCODE" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("expired", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Validate_TotalUsageLimitReached_Returns400WithReason()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "ONETIME", maxUsageCount: 1);

        // One active booking already holds the only usage of the code.
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (bookingGuest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var bookingId = await BookingSeed.SeedBookingForUserAsync(
            factory, houseId, email, "Pending",
            checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20),
            checkOut: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(24));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OnlineBooking.Api.Data.AppDbContext>();
        var booking = await db.Bookings.FirstAsync(b => b.Id == bookingId);
        booking.PromoCode = "ONETIME";
        await db.SaveChangesAsync();

        using var otherGuest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var response = await otherGuest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "ONETIME" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("usage limit", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Validate_PerUserLimitAppliesOnlyToTheCurrentUser()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "ONCEPERUSER", maxUsagePerUser: 1);

        // The first guest already used the code once.
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (firstGuest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var bookingId = await BookingSeed.SeedBookingForUserAsync(
            factory, houseId, email, "Pending",
            checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20),
            checkOut: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(24));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OnlineBooking.Api.Data.AppDbContext>();
        var booking = await db.Bookings.FirstAsync(b => b.Id == bookingId);
        booking.PromoCode = "ONCEPERUSER";
        await db.SaveChangesAsync();

        var first = await firstGuest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "ONCEPERUSER" });
        Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);

        // The limit is per user: a different guest can still use the code.
        using var secondGuest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var second = await secondGuest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "ONCEPERUSER" });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Validate_CancelledBookingsDoNotCountAsUsage()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "RELEASED", maxUsageCount: 1);

        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var bookingId = await BookingSeed.SeedBookingForUserAsync(
            factory, houseId, email, "Cancelled",
            checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20),
            checkOut: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(24));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OnlineBooking.Api.Data.AppDbContext>();
        var booking = await db.Bookings.FirstAsync(b => b.Id == bookingId);
        booking.PromoCode = "RELEASED";
        await db.SaveChangesAsync();

        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "RELEASED" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Validate_DoesNotConsumeUsage()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = await CreateAdminClientAsync(factory);
        await CreatePromoCodeAsync(admin, "TWOCHECKS", maxUsageCount: 1);

        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var first = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "TWOCHECKS" });
        var second = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { code = "TWOCHECKS" });

        // Repeated validation keeps succeeding: validation never consumes the usage.
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Validate_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/promo-codes/validate", new { code = "SUMMER10" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Validate_MissingCode_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/promo-codes/validate", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
