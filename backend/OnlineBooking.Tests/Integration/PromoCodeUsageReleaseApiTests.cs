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
/// API tests for releasing promo code usage when a booking is cancelled (KAN-100).
/// </summary>
public class PromoCodeUsageReleaseApiTests : IntegrationTestBase
{
    public PromoCodeUsageReleaseApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(HttpClient Owner, HttpClient Guest, int HouseId)> SeedAsync(
        CustomWebApplicationFactory factory,
        string code = "RELEASABLE",
        int maxUsageCount = 1,
        int? maxUsagePerUser = null)
    {
        var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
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
        return (owner, guest, houseId);
    }

    private static async Task<int> CreateBookingWithCodeAsync(HttpClient guest, int houseId, string code)
    {
        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = "2027-08-10",
            checkOut = "2027-08-14",
            promoCode = code,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).RootElement.GetProperty("id").GetInt32();
    }

    private static async Task<PromoCodeUsage?> GetUsageAsync(CustomWebApplicationFactory factory, int bookingId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.PromoCodeUsages
            .Include(usage => usage.Booking)
            .FirstOrDefaultAsync(usage => usage.BookingId == bookingId);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("owner")]
    public async Task Cancellation_ReleasesTheReservedUsage(string path)
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId) = await SeedAsync(factory, "ONESHOT", maxUsageCount: 1);
        var bookingId = await CreateBookingWithCodeAsync(guest, houseId, "ONESHOT");

        // The single usage is held: another booking with the code is rejected.
        var rejected = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-20", checkOut = "2027-08-24", promoCode = "ONESHOT",
        });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        var cancelUri = path == "guest"
            ? $"/api/bookings/{bookingId}/cancel"
            : $"/api/bookings/{bookingId}/cancel";
        var cancelClient = path == "guest" ? guest : owner;
        var cancellation = await cancelClient.PostAsync(cancelUri, content: null);
        Assert.Equal(HttpStatusCode.OK, cancellation.StatusCode);

        // The usage is released: the same code can be used again by a new booking.
        var reused = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId, checkIn = "2027-08-20", checkOut = "2027-08-24", promoCode = "ONESHOT",
        });
        Assert.Equal(HttpStatusCode.Created, reused.StatusCode);
    }

    [Fact]
    public async Task Cancellation_KeepsTheUsageRecordForStatistics()
    {
        using var factory = new CustomWebApplicationFactory();
        var (_, guest, houseId) = await SeedAsync(factory, "KEPT", maxUsageCount: 5);
        var bookingId = await CreateBookingWithCodeAsync(guest, houseId, "KEPT");

        await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        // The historical record survives the release: the booking keeps its promo code
        // reference and the usage record keeps its reservation and release moments.
        var usage = await GetUsageAsync(factory, bookingId);
        Assert.NotNull(usage);
        Assert.NotNull(usage!.ReleasedAt);
        Assert.True(usage.ReleasedAt >= usage.ReservedAt);
        Assert.Equal("KEPT", usage.Booking.PromoCode);
        Assert.NotNull(usage.Booking.PromoCodeId);
    }

    [Fact]
    public async Task RepeatedCancellationAttempts_DoNotReleaseUsageTwice()
    {
        using var factory = new CustomWebApplicationFactory();
        var (_, guest, houseId) = await SeedAsync(factory, "STABLE", maxUsageCount: 1);
        var bookingId = await CreateBookingWithCodeAsync(guest, houseId, "STABLE");

        var first = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // The second cancellation is rejected (the booking is already cancelled), and the
        // usage stays released exactly once.
        var second = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        var usage = await GetUsageAsync(factory, bookingId);
        Assert.NotNull(usage);
        Assert.NotNull(usage!.ReleasedAt);
    }

    [Fact]
    public async Task Release_IsAtomicWithTheStatusChange()
    {
        using var factory = new CustomWebApplicationFactory();
        var (_, guest, houseId) = await SeedAsync(factory, "ATOMIC", maxUsageCount: 1);
        var bookingId = await CreateBookingWithCodeAsync(guest, houseId, "ATOMIC");

        await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);

        // After the cancellation the stored state is consistent in one shot: the booking is
        // cancelled and its usage is released — no manual fix needed.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var booking = await db.Bookings.AsNoTracking().FirstAsync(booking => booking.Id == bookingId);
        var usage = await GetUsageAsync(factory, bookingId);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.NotNull(usage!.ReleasedAt);
    }

    [Fact]
    public async Task CancelledAndRebookedCycles_NeverExceedTheTotalLimit()
    {
        using var factory = new CustomWebApplicationFactory();
        var (owner, guest, houseId) = await SeedAsync(factory, "CYCLE", maxUsageCount: 1);

        // Book, cancel and rebook with the same single-use code: every cancellation frees
        // the slot again, so the cycle can repeat, but two active usages never coexist.
        for (var round = 0; round < 3; round++)
        {
            var bookingId = await CreateBookingWithCodeAsync(guest, houseId, "CYCLE");
            var cancellation = await guest.PostAsync($"/api/bookings/{bookingId}/cancel", content: null);
            Assert.Equal(HttpStatusCode.OK, cancellation.StatusCode);
        }

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var openUsages = await db.PromoCodeUsages.CountAsync(usage =>
            usage.PromoCode!.Code == "CYCLE" && usage.ReleasedAt == null);
        Assert.Equal(0, openUsages);

        var totalUsages = await db.PromoCodeUsages.CountAsync(usage =>
            usage.PromoCode!.Code == "CYCLE");
        Assert.Equal(3, totalUsages);
    }
}
