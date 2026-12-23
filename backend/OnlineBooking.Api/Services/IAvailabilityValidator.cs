namespace OnlineBooking.Api.Services;

/// <summary>
/// The shared booking period validation used by every flow that reserves dates. It checks
/// whether a stay period is free for a house: a period is unavailable when any of its nights
/// is covered by a pending or confirmed booking of that house. Dates of cancelled bookings
/// are free again.
/// </summary>
public interface IAvailabilityValidator
{
    /// <summary>
    /// Validates that the stay period from <paramref name="checkIn"/> to
    /// <paramref name="checkOut"/> (check-out excluded) is free for the house.
    /// </summary>
    /// <exception cref="ArgumentException">The stay period is invalid (no night covered).</exception>
    Task<AvailabilityResult> ValidateAsync(
        int houseId,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken cancellationToken = default);
}
