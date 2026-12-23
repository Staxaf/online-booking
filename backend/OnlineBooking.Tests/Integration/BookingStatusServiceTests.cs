using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the booking status management service: transitions are applied only when the
/// lifecycle allows them and the actor may perform them, and every status change updates
/// the date availability together with the booking.
/// </summary>
public class BookingStatusServiceTests : IntegrationTestBase
{
    public BookingStatusServiceTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<(House House, Booking Booking, int OwnerId, int GuestId)> SeedPendingBookingAsync()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, Today.AddDays(10), Today.AddDays(14)));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var booking = await db.Bookings
            .Include(b => b.House)
            .FirstAsync(b => b.HouseId == house.Id);
        return (house, booking, house.OwnerId, booking.UserId);
    }

    private async Task<TransitionResult> TransitionAsync(int bookingId, string target, int actorUserId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IBookingStatusService>();
        var booking = await db.Bookings
            .Include(b => b.House)
            .FirstAsync(b => b.Id == bookingId);
        return await service.TransitionAsync(booking, target, actorUserId);
    }

    [Fact]
    public async Task Transition_PendingToConfirmed_ByHouseOwner_Succeeds()
    {
        var (_, booking, ownerId, _) = await SeedPendingBookingAsync();

        var result = await TransitionAsync(booking.Id, BookingStatus.Confirmed, ownerId);

        Assert.True(result.Success);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.Bookings.AsNoTracking().FirstAsync(b => b.Id == booking.Id);
            Assert.Equal(BookingStatus.Confirmed, stored.Status);
            Assert.True(stored.UpdatedAt >= stored.CreatedAt);
        }
    }

    [Fact]
    public async Task Transition_PendingToConfirmed_ByBookingGuest_IsRejected()
    {
        var (_, booking, _, guestId) = await SeedPendingBookingAsync();

        var result = await TransitionAsync(booking.Id, BookingStatus.Confirmed, guestId);

        Assert.False(result.Success);
        Assert.Equal(TransitionFailure.NotAllowedForActor, result.Failure);
    }

    [Fact]
    public async Task Transition_ByUninvolvedUser_IsRejected()
    {
        var (_, booking, _, _) = await SeedPendingBookingAsync();

        var result = await TransitionAsync(booking.Id, BookingStatus.Confirmed, actorUserId: -1);

        Assert.False(result.Success);
        Assert.Equal(TransitionFailure.NotAllowedForActor, result.Failure);
    }

    [Fact]
    public async Task Transition_ConfirmedToCancelled_ByBookingGuest_Succeeds()
    {
        var (_, booking, ownerId, guestId) = await SeedPendingBookingAsync();
        await TransitionAsync(booking.Id, BookingStatus.Confirmed, ownerId);

        var result = await TransitionAsync(booking.Id, BookingStatus.Cancelled, guestId);

        Assert.True(result.Success);
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Confirmed)]
    public async Task Transition_ToCancelled_ByBookingGuest_Succeeds(string currentStatus)
    {
        var (_, booking, ownerId, guestId) = await SeedPendingBookingAsync();
        if (currentStatus == BookingStatus.Confirmed)
        {
            await TransitionAsync(booking.Id, BookingStatus.Confirmed, ownerId);
        }

        var result = await TransitionAsync(booking.Id, BookingStatus.Cancelled, guestId);

        Assert.True(result.Success);
    }

    [Fact]
    public async Task Transition_ConfirmingACancelledBooking_IsRejected()
    {
        var (_, booking, ownerId, guestId) = await SeedPendingBookingAsync();
        await TransitionAsync(booking.Id, BookingStatus.Cancelled, guestId);

        var result = await TransitionAsync(booking.Id, BookingStatus.Confirmed, ownerId);

        Assert.False(result.Success);
        Assert.Equal(TransitionFailure.InvalidTransition, result.Failure);
    }

    [Fact]
    public async Task Transition_ConfirmedBackToPending_IsRejected()
    {
        var (_, booking, ownerId, _) = await SeedPendingBookingAsync();
        await TransitionAsync(booking.Id, BookingStatus.Confirmed, ownerId);

        var result = await TransitionAsync(booking.Id, BookingStatus.Pending, ownerId);

        Assert.False(result.Success);
        Assert.Equal(TransitionFailure.InvalidTransition, result.Failure);
    }

    [Fact]
    public async Task Transition_UnknownTargetStatus_IsRejected()
    {
        var (_, booking, ownerId, _) = await SeedPendingBookingAsync();

        var result = await TransitionAsync(booking.Id, "Rejected", ownerId);

        Assert.False(result.Success);
        Assert.Equal(TransitionFailure.InvalidTransition, result.Failure);
    }

    [Fact]
    public async Task Transition_StatusChangeIsVisibleInBookingResponses()
    {
        var owner = await CreateAuthenticatedClientAsync(Factory, "Owner");
        var houseId = await CreateHouseAsync(owner);
        var guest = await CreateAuthenticatedClientAsync(Factory, "Guest");
        var create = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId,
            checkIn = Iso(Today.AddDays(10)),
            checkOut = Iso(Today.AddDays(12)),
            guests = 1,
        });
        var bookingId = (await ReadJsonAsync(create)).RootElement.GetProperty("id").GetInt32();

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ownerId = await db.Houses.Where(h => h.Id == houseId).Select(h => h.OwnerId).FirstAsync();
            var service = scope.ServiceProvider.GetRequiredService<IBookingStatusService>();
            var booking = await db.Bookings.Include(b => b.House).FirstAsync(b => b.Id == bookingId);
            Assert.True((await service.TransitionAsync(booking, BookingStatus.Confirmed, ownerId)).Success);
        }

        // The guest immediately sees the new status in the booking details.
        var details = await guest.GetAsync($"/api/bookings/{bookingId}");
        var body = await ReadJsonAsync(details);
        Assert.Equal("Confirmed", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Transition_UpdatesDateAvailabilityTogetherWithTheStatus()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, Today.AddDays(10), Today.AddDays(14)));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IBookingStatusService>();
        var validator = scope.ServiceProvider.GetRequiredService<IAvailabilityValidator>();

        var booking = await db.Bookings.Include(b => b.House).FirstAsync(b => b.HouseId == house.Id);

        // While pending, the dates are taken.
        Assert.False((await validator.ValidateAsync(house.Id, Today.AddDays(10), Today.AddDays(14))).IsAvailable);

        // Cancelled: the dates become available again in the same operation.
        Assert.True((await service.TransitionAsync(booking, BookingStatus.Cancelled, booking.UserId)).Success);
        Assert.True((await validator.ValidateAsync(house.Id, Today.AddDays(10), Today.AddDays(14))).IsAvailable);
    }
}
