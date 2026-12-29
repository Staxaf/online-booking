namespace OnlineBooking.Api.Contracts;

/// <summary>One calendar date with its availability status.</summary>
/// <param name="Date">The calendar date.</param>
/// <param name="Status">
/// Availability of the date: <c>available</c> (free), <c>occupied</c> (covered by a pending
/// booking) or <c>blocked</c> (covered by a confirmed booking).
/// </param>
public sealed record CalendarDayResponse(DateOnly Date, string Status);

/// <summary>
/// The availability calendar of a house: every date of the requested period with its status.
/// </summary>
/// <param name="HouseId">Id of the house.</param>
/// <param name="From">First date of the period (inclusive).</param>
/// <param name="To">Last date of the period (inclusive).</param>
/// <param name="Dates">One entry per date of the period, in order.</param>
public sealed record AvailabilityCalendarResponse(
    int HouseId,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<CalendarDayResponse> Dates);
