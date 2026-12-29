namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Error returned when a booking is rejected because its period overlaps existing bookings.
/// <paramref name="ConflictingDates"/> lists the nights of the requested stay that are
/// already taken, so clients can highlight them in the calendar.
/// </summary>
/// <param name="Message">Human-readable error description.</param>
/// <param name="ConflictingDates">The nights of the requested stay that are already taken.</param>
public sealed record BookingConflictResponse(string Message, IReadOnlyList<DateOnly> ConflictingDates);
