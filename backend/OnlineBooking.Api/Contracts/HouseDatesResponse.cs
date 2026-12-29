namespace OnlineBooking.Api.Contracts;

/// <summary>
/// A list of dates of a house — the occupied dates (taken by pending or confirmed bookings)
/// or the available dates (free for booking). Shared by both endpoints so clients get one
/// consistent format.
/// </summary>
/// <param name="HouseId">Id of the house.</param>
/// <param name="Dates">The dates in YYYY-MM-DD format, ascending and without duplicates.</param>
public sealed record HouseDatesResponse(int HouseId, IReadOnlyList<DateOnly> Dates);
