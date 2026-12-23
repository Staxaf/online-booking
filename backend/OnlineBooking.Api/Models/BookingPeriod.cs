namespace OnlineBooking.Api.Models;

/// <summary>
/// Pure period arithmetic shared by every availability calculation. A stay covers the
/// nights from check-in (inclusive) to check-out (exclusive): the check-out day itself is
/// not a night, so a guest may arrive on the day another guest departs.
/// </summary>
public static class BookingPeriod
{
    /// <summary>
    /// Returns the nights of a stay: every date from <paramref name="checkIn"/> (inclusive)
    /// to <paramref name="checkOut"/> (exclusive). The check-out day is not a night.
    /// </summary>
    public static IEnumerable<DateOnly> Nights(DateOnly checkIn, DateOnly checkOut)
    {
        for (var night = checkIn; night < checkOut; night = night.AddDays(1))
        {
            yield return night;
        }
    }

    /// <summary>
    /// Returns the number of nights of a stay (at least one night is required).
    /// </summary>
    public static int NightsCount(DateOnly checkIn, DateOnly checkOut) => checkOut.DayNumber - checkIn.DayNumber;

    /// <summary>
    /// Whether two stays share at least one night. Stays that merely touch — the check-out
    /// day of one being the check-in day of the other — do not overlap.
    /// </summary>
    public static bool Overlaps(DateOnly firstCheckIn, DateOnly firstCheckOut, DateOnly secondCheckIn, DateOnly secondCheckOut) =>
        firstCheckIn < secondCheckOut && secondCheckIn < firstCheckOut;
}
