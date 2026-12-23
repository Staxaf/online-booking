using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// The shared cancellation flow used by every path that cancels a booking (the house owner
/// and the booking guest). Cancelling releases all dates covered by the booking
/// automatically: availability is derived from the pending and confirmed bookings, so the
/// status change and the release are one atomic operation — no manual action and no partial
/// state are possible.
/// </summary>
public interface IBookingCancellationService
{
    /// <summary>
    /// Cancels a pending or confirmed booking for the given actor (the owner of the booked
    /// house or the booking guest) in a single save. The covered dates become available
    /// again together with the status change.
    /// </summary>
    Task<TransitionResult> CancelAsync(
        Booking booking,
        int actorUserId,
        CancellationToken cancellationToken = default);
}
