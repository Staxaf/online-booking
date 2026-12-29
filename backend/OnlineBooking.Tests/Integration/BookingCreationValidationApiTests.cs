using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the availability re-validation during booking creation: the period is validated
/// again inside the transaction that saves the booking, so two users cannot book the same
/// dates, and the rejected request returns the conflicting dates.
/// </summary>
public class BookingCreationValidationApiTests : IntegrationTestBase
{
    public BookingCreationValidationApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    [Fact]
    public async Task SecondBooking_SamePeriod_IsRejectedWithConflictingDates()
    {
        var ownerClient = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(ownerClient);
        var first = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var second = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var created = await first.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(14)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var rejected = await second.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(14)),
            guests = 2,
        });

        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var body = await ReadJsonAsync(rejected);
        Assert.Contains("not available", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);

        // All four nights of the requested stay are taken.
        var conflicting = body.RootElement.GetProperty("conflictingDates");
        Assert.Equal(4, conflicting.GetArrayLength());
        Assert.Equal(Iso(Today.AddDays(10)), conflicting[0].GetString());
        Assert.Equal(Iso(Today.AddDays(13)), conflicting[3].GetString());
    }

    [Fact]
    public async Task SecondBooking_PartialOverlap_ReturnsOnlyTheRequestedStayConflictingNights()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Confirmed, Today.AddDays(10), Today.AddDays(14)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        // Requested stay nights: 12..17; taken nights of the confirmed booking: 10..13.
        // The conflict is on 12 and 13 only.
        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = house.Id,
            checkIn = Iso(Today.AddDays(12)),
            checkOut = Iso(Today.AddDays(18)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflicting = (await ReadJsonAsync(response)).RootElement.GetProperty("conflictingDates");

        Assert.Equal(2, conflicting.GetArrayLength());
        Assert.Equal(Iso(Today.AddDays(12)), conflicting[0].GetString());
        Assert.Equal(Iso(Today.AddDays(13)), conflicting[1].GetString());
    }

    [Fact]
    public async Task SecondBooking_AdjacentPeriod_IsAccepted()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Confirmed, Today.AddDays(10), Today.AddDays(14)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        // Check-in on the check-out day of the confirmed booking: no shared night.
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
    public async Task PendingBooking_BlocksNewOverlappingBookings()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, Today.AddDays(10), Today.AddDays(14)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = house.Id,
            checkIn = Iso(Today.AddDays(11)),
            checkOut = Iso(Today.AddDays(13)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CancelledBooking_DoesNotBlockNewBookings()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Cancelled, Today.AddDays(10), Today.AddDays(14)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = house.Id,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(14)),
            guests = 1,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RejectedBooking_IsNotPersisted()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Confirmed, Today.AddDays(10), Today.AddDays(14)));
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var response = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = house.Id,
            checkIn = Iso(Today.AddDays(12)),
            checkOut = Iso(Today.AddDays(16)),
            guests = 1,
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Bookings.CountAsync(booking => booking.HouseId == house.Id));
    }

    [Fact]
    public async Task TwoUsersBookingInSequence_ExactlyOneSucceeds()
    {
        var ownerClient = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(ownerClient);
        var first = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var second = await CreateAuthenticatedClientAsync(Factory, "Guest");

        var payload = new
        {
            houseId,
            checkIn = Iso(Today.AddDays(20)),
            checkOut = Iso(Today.AddDays(24)),
            guests = 2,
        };

        var firstResult = await first.PostAsJsonAsync("/api/bookings", payload);
        var secondResult = await second.PostAsJsonAsync("/api/bookings", payload);

        Assert.Equal(HttpStatusCode.Created, firstResult.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResult.StatusCode);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var bookings = await db.Bookings.Where(booking => booking.HouseId == houseId).ToListAsync();
        Assert.Single(bookings);
    }
}
