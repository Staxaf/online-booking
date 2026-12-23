using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Default implementation of <see cref="IAvailabilityValidator"/>. The overlap rule is the
/// single source for every flow that reserves dates (booking creation and booking
/// confirmation): two stays conflict only when they share a night, so a check-in on the
/// check-out day of another booking is allowed.
/// </summary>
public sealed class AvailabilityValidator : IAvailabilityValidator
{
    private readonly AppDbContext _db;

    public AvailabilityValidator(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<AvailabilityResult> ValidateAsync(
        int houseId,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken cancellationToken = default)
    {
        if (checkIn >= checkOut)
        {
            throw new ArgumentException("Check-out must be after check-in; a stay covers at least one night.");
        }

        // Active (pending or confirmed) bookings of the house that share at least one night
        // with the requested period. Cancelled bookings do not occupy dates.
        var overlapping = await _db.Bookings
            .Where(booking => booking.HouseId == houseId
                && booking.Status != BookingStatus.Cancelled
                && booking.CheckIn < checkOut
                && checkIn < booking.CheckOut)
            .Select(booking => new { booking.CheckIn, booking.CheckOut })
            .ToListAsync(cancellationToken);

        if (overlapping.Count == 0)
        {
            return AvailabilityResult.Free;
        }

        // The nights of the requested stay that are already taken.
        var conflictingDates = BookingPeriod.Nights(checkIn, checkOut)
            .Where(night => overlapping.Any(booking => booking.CheckIn <= night && night < booking.CheckOut))
            .ToList();

        return new AvailabilityResult(IsAvailable: false, conflictingDates);
    }

    /// <inheritdoc />
    public async Task<AvailabilityResult> ValidateForConfirmationAsync(
        int bookingId,
        int houseId,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken cancellationToken = default)
    {
        if (checkIn >= checkOut)
        {
            throw new ArgumentException("Check-out must be after check-in; a stay covers at least one night.");
        }

        // Only other confirmed bookings of the house block a confirmation; the booking being
        // confirmed never conflicts with itself, and pending bookings do not block.
        var overlapping = await _db.Bookings
            .Where(booking => booking.HouseId == houseId
                && booking.Id != bookingId
                && booking.Status == BookingStatus.Confirmed
                && booking.CheckIn < checkOut
                && checkIn < booking.CheckOut)
            .Select(booking => new { booking.CheckIn, booking.CheckOut })
            .ToListAsync(cancellationToken);

        if (overlapping.Count == 0)
        {
            return AvailabilityResult.Free;
        }

        var conflictingDates = BookingPeriod.Nights(checkIn, checkOut)
            .Where(night => overlapping.Any(booking => booking.CheckIn <= night && night < booking.CheckOut))
            .ToList();

        return new AvailabilityResult(IsAvailable: false, conflictingDates);
    }
}
