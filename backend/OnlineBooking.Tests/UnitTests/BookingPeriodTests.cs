using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Tests of the pure period arithmetic that defines when two stays conflict: a stay covers
/// the nights from check-in (inclusive) to check-out (exclusive).
/// </summary>
public class BookingPeriodTests
{
    [Fact]
    public void Nights_CoversCheckInUntilDayBeforeCheckOut()
    {
        var nights = BookingPeriod.Nights(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 13)).ToList();

        Assert.Equal([new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 12)], nights);
    }

    [Fact]
    public void NightsCount_MatchesNightsEnumerated()
    {
        const int checkIn = 2027, checkOut = 2027;

        var nights = BookingPeriod.Nights(new DateOnly(checkIn, 2, 1), new DateOnly(checkOut, 3, 1)).ToList();

        Assert.Equal(28, nights.Count);
        Assert.Equal(BookingPeriod.NightsCount(new DateOnly(checkIn, 2, 1), new DateOnly(checkOut, 3, 1)), nights.Count);
    }

    [Fact]
    public void Overlaps_IdenticalPeriods_Conflict()
    {
        Assert.True(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15),
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15)));
    }

    [Fact]
    public void Overlaps_PartialOverlapBeforeAndAfter_Conflict()
    {
        Assert.True(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15),
            new DateOnly(2027, 1, 13), new DateOnly(2027, 1, 20)));

        Assert.True(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15),
            new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 12)));
    }

    [Fact]
    public void Overlaps_ContainedPeriod_Conflicts()
    {
        Assert.True(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20),
            new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 14)));
    }

    [Fact]
    public void Overlaps_CheckInOnCheckOutDayOfAnotherBooking_IsAllowed()
    {
        // The boundary rule: check-out day is not a night, so a guest may arrive on the day
        // another guest departs.
        Assert.False(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15),
            new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 20)));
    }

    [Fact]
    public void Overlaps_AdacentSingleNights_DoNotConflict()
    {
        Assert.False(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11),
            new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 12)));
    }

    [Fact]
    public void Overlaps_DisjointPeriods_DoNotConflict()
    {
        Assert.False(BookingPeriod.Overlaps(
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15),
            new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 5)));
    }
}
