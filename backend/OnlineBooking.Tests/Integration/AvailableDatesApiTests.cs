using System.Net;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the available dates API: dates not covered by active bookings and not in the
/// past, within the requested period, in the same format as the occupied dates endpoint.
/// </summary>
public class AvailableDatesApiTests : IntegrationTestBase
{
    public AvailableDatesApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    [Fact]
    public async Task AvailableDates_MixedBookings_ReturnsFreeDatesOfThePeriod()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, Today.AddDays(5), Today.AddDays(7)),
            (BookingStatus.Confirmed, Today.AddDays(10), Today.AddDays(12)),
            (BookingStatus.Cancelled, Today.AddDays(20), Today.AddDays(22)));

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/available-dates?from={Iso(Today.AddDays(1))}&to={Iso(Today.AddDays(15))}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");

        // 15 dates of the period minus the 4 nights taken by the active bookings; the
        // cancelled booking keeps its dates bookable.
        Assert.Equal(11, dates.GetArrayLength());
        var expected = new[]
        {
            Today.AddDays(1), Today.AddDays(2), Today.AddDays(3), Today.AddDays(4),
            Today.AddDays(7), Today.AddDays(8), Today.AddDays(9),
            Today.AddDays(12), Today.AddDays(13), Today.AddDays(14), Today.AddDays(15),
        };
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(Iso(expected[i]), dates[i].GetString());
        }
    }

    [Fact]
    public async Task AvailableDates_PastDatesAreExcluded()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/available-dates?from={Iso(Today.AddDays(-10))}&to={Iso(Today.AddDays(5))}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");

        // The period starts at today even though it was requested from 10 days ago.
        Assert.Equal(6, dates.GetArrayLength());
        Assert.Equal(Iso(Today), dates[0].GetString());
        Assert.Equal(Iso(Today.AddDays(5)), dates[5].GetString());
    }

    [Fact]
    public async Task AvailableDates_PeriodEntirelyInThePast_ReturnsEmptyList()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/available-dates?from={Iso(Today.AddDays(-20))}&to={Iso(Today.AddDays(-10))}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");
        Assert.Equal(0, dates.GetArrayLength());
    }

    [Fact]
    public async Task AvailableDates_WithoutRange_ReturnsTheNextYearFromToday()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync($"/api/houses/{house.Id}/available-dates");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");

        Assert.Equal(366, dates.GetArrayLength());
        Assert.Equal(Iso(Today), dates[0].GetString());
        Assert.Equal(Iso(Today.AddDays(365)), dates[365].GetString());
    }

    [Fact]
    public async Task AvailableDates_UnknownHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/available-dates");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AvailableDates_OnlyOneRangeBound_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync($"/api/houses/{house.Id}/available-dates?to={Iso(Today.AddDays(5))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AvailableDates_FromAfterTo_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/available-dates?from={Iso(Today.AddDays(10))}&to={Iso(Today.AddDays(1))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AvailableDates_UnparseableDate_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/available-dates?from=not-a-date&to={Iso(Today.AddDays(5))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
