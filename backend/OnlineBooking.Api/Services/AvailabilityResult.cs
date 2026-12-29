namespace OnlineBooking.Api.Services;

/// <summary>
/// The result of a booking period availability validation: whether the period is free and,
/// when it is not, the nights of the requested stay that conflict with existing bookings.
/// </summary>
public sealed record AvailabilityResult(bool IsAvailable, IReadOnlyList<DateOnly> ConflictingDates)
{
    /// <summary>A successfully validated (free) period.</summary>
    public static AvailabilityResult Free { get; } = new(true, []);
}
