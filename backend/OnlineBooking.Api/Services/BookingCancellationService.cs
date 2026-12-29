using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Default implementation of <see cref="IBookingCancellationService"/>.
/// </summary>
public sealed class BookingCancellationService : IBookingCancellationService
{
    private readonly AppDbContext _db;

    public BookingCancellationService(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<TransitionResult> CancelAsync(
        Booking booking,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (booking.Status == BookingStatus.Cancelled)
        {
            return TransitionResult.Invalid("This booking is already cancelled.");
        }

        if (booking.House is null)
        {
            booking.House = await _db.Houses.FirstAsync(house => house.Id == booking.HouseId, cancellationToken);
        }

        // The house owner and the booking guest may cancel; everyone else is rejected.
        var byHouseOwner = booking.House.OwnerId == actorUserId;
        var byBookingGuest = booking.UserId == actorUserId;
        if (!BookingTransitions.IsAllowedFor(booking.Status, BookingStatus.Cancelled, byHouseOwner, byBookingGuest))
        {
            return TransitionResult.NotAllowed(
                "Only the owner of the house or the booking guest can cancel this booking.");
        }

        // One atomic save: the status changes to cancelled together with the cancellation
        // timestamp and the cancelling party, and the covered dates are released in the same
        // operation (availability is derived from the statuses). A promo code usage the
        // booking holds is released in the same save, so the code becomes usable again; the
        // usage record itself is kept for statistics. The release is idempotent: only an
        // open (unreleased) usage is touched, so repeated attempts never release twice.
        var usage = await _db.PromoCodeUsages
            .FirstOrDefaultAsync(usage => usage.BookingId == booking.Id && usage.ReleasedAt == null, cancellationToken);
        if (usage is not null)
        {
            usage.ReleasedAt = DateTime.UtcNow;
        }

        booking.Status = BookingStatus.Cancelled;
        booking.UpdatedAt = DateTime.UtcNow;
        booking.CancelledAt = booking.UpdatedAt;
        booking.CancelledBy = byHouseOwner ? CancellationParty.Owner : CancellationParty.Guest;
        await _db.SaveChangesAsync(cancellationToken);

        return TransitionResult.Ok;
    }
}
