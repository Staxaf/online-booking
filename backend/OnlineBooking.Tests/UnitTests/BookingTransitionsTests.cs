using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Tests of the booking lifecycle rules: which status transitions exist and who may perform
/// them.
/// </summary>
public class BookingTransitionsTests
{
    [Theory]
    [InlineData(BookingStatus.Pending, BookingStatus.Confirmed, true)]
    [InlineData(BookingStatus.Pending, BookingStatus.Cancelled, true)]
    [InlineData(BookingStatus.Confirmed, BookingStatus.Cancelled, true)]
    [InlineData(BookingStatus.Pending, BookingStatus.Pending, false)]
    [InlineData(BookingStatus.Confirmed, BookingStatus.Pending, false)]
    [InlineData(BookingStatus.Confirmed, BookingStatus.Confirmed, false)]
    [InlineData(BookingStatus.Cancelled, BookingStatus.Confirmed, false)]
    [InlineData(BookingStatus.Cancelled, BookingStatus.Cancelled, false)]
    public void IsAllowed_MatchesTheLifecycle(string current, string target, bool expected)
    {
        Assert.Equal(expected, BookingTransitions.IsAllowed(current, target));
    }

    [Fact]
    public void Confirmation_IsAllowedOnlyForTheHouseOwner()
    {
        Assert.True(BookingTransitions.IsAllowedFor(BookingStatus.Pending, BookingStatus.Confirmed, byHouseOwner: true, byBookingGuest: false));
        Assert.False(BookingTransitions.IsAllowedFor(BookingStatus.Pending, BookingStatus.Confirmed, byHouseOwner: false, byBookingGuest: true));
        Assert.False(BookingTransitions.IsAllowedFor(BookingStatus.Pending, BookingStatus.Confirmed, byHouseOwner: false, byBookingGuest: false));
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Confirmed)]
    public void Cancellation_IsAllowedForTheHouseOwnerAndTheBookingGuest(string current)
    {
        Assert.True(BookingTransitions.IsAllowedFor(current, BookingStatus.Cancelled, byHouseOwner: true, byBookingGuest: false));
        Assert.True(BookingTransitions.IsAllowedFor(current, BookingStatus.Cancelled, byHouseOwner: false, byBookingGuest: true));
        Assert.False(BookingTransitions.IsAllowedFor(current, BookingStatus.Cancelled, byHouseOwner: false, byBookingGuest: false));
    }
}
