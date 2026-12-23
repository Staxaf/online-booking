using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Applies booking status transitions according to the lifecycle rules of
/// <see cref="BookingTransitions"/>: which transitions exist and who may perform them. The
/// availability of the covered dates follows the status automatically, because it is derived
/// from the pending and confirmed bookings.
/// </summary>
public interface IBookingStatusService
{
    /// <summary>
    /// Validates and applies a status transition for the acting user in a single save: the
    /// status and the last-update moment change together or not at all.
    /// </summary>
    /// <param name="booking">The booking to transition; its house is loaded when missing.</param>
    /// <param name="targetStatus">The target status (see <see cref="BookingStatus"/>).</param>
    /// <param name="actorUserId">The acting user; must be the house owner or the booking guest.</param>
    Task<TransitionResult> TransitionAsync(
        Booking booking,
        string targetStatus,
        int actorUserId,
        CancellationToken cancellationToken = default);
}
