using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Default implementation of <see cref="IBookingStatusService"/>.
/// </summary>
public sealed class BookingStatusService : IBookingStatusService
{
    private readonly AppDbContext _db;

    public BookingStatusService(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<TransitionResult> TransitionAsync(
        Booking booking,
        string targetStatus,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (!BookingStatus.All.Contains(targetStatus))
        {
            return TransitionResult.Invalid(
                $"Unknown booking status '{targetStatus}'.");
        }

        if (!BookingTransitions.IsAllowed(booking.Status, targetStatus))
        {
            return TransitionResult.Invalid(
                $"A {booking.Status.ToLowerInvariant()} booking cannot change to {targetStatus.ToLowerInvariant()}.");
        }

        // Who the acting user is, relative to the booking.
        if (booking.House is null)
        {
            booking.House = await _db.Houses.FirstAsync(house => house.Id == booking.HouseId, cancellationToken);
        }

        var byHouseOwner = booking.House.OwnerId == actorUserId;
        var byBookingGuest = booking.UserId == actorUserId;

        if (!BookingTransitions.IsAllowedFor(booking.Status, targetStatus, byHouseOwner, byBookingGuest))
        {
            var message = targetStatus == BookingStatus.Confirmed
                ? "Only the owner of the house can confirm a booking."
                : "Only the owner of the house or the booking guest can cancel a booking.";
            return TransitionResult.NotAllowed(message);
        }

        // The status change and the update moment are saved in one operation; date
        // availability follows automatically because it is derived from the statuses.
        booking.Status = targetStatus;
        booking.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return TransitionResult.Ok;
    }
}
