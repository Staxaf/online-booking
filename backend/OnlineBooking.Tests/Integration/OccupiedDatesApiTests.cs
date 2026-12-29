using System.Net;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the occupied dates API: the nights covered by pending and confirmed bookings
/// are returned for the date picker; dates of cancelled bookings are excluded.
/// </summary>
public class OccupiedDatesApiTests : IntegrationTestBase
{
    public OccupiedDatesApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task OccupiedDates_MixedBookings_ReturnsNightsOfActiveBookingsOnly()
    {
        // Nights: pending 6/3–6/4, confirmed 6/6–6/7, cancelled 6/20–6/21 (excluded).
        // The check-out days (6/5, 6/8) are not nights and stay free.
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, new DateOnly(2027, 6, 3), new DateOnly(2027, 6, 5)),
            (BookingStatus.Confirmed, new DateOnly(2027, 6, 6), new DateOnly(2027, 6, 8)),
            (BookingStatus.Cancelled, new DateOnly(2027, 6, 20), new DateOnly(2027, 6, 22)));

        var response = await Client.GetAsync($"/api/houses/{house.Id}/occupied-dates");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);

        Assert.Equal(house.Id, body.RootElement.GetProperty("houseId").GetInt32());
        var dates = body.RootElement.GetProperty("dates");
        Assert.Equal(4, dates.GetArrayLength());
        Assert.Equal("2027-06-03", dates[0].GetString());
        Assert.Equal("2027-06-04", dates[1].GetString());
        Assert.Equal("2027-06-06", dates[2].GetString());
        Assert.Equal("2027-06-07", dates[3].GetString());
    }

    [Fact]
    public async Task OccupiedDates_WithRangeFilter_LimitsTheResponse()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, new DateOnly(2027, 6, 3), new DateOnly(2027, 6, 5)),
            (BookingStatus.Confirmed, new DateOnly(2027, 6, 6), new DateOnly(2027, 6, 8)));

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/occupied-dates?from=2027-06-04&to=2027-06-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");

        Assert.Equal(2, dates.GetArrayLength());
        Assert.Equal("2027-06-04", dates[0].GetString());
        Assert.Equal("2027-06-06", dates[1].GetString());
    }

    [Fact]
    public async Task OccupiedDates_HouseWithoutBookings_ReturnsEmptyList()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync($"/api/houses/{house.Id}/occupied-dates");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");
        Assert.Equal(0, dates.GetArrayLength());
    }

    [Fact]
    public async Task OccupiedDates_UnknownHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/occupied-dates");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OccupiedDates_OnlyOneRangeBound_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync($"/api/houses/{house.Id}/occupied-dates?from=2027-06-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OccupiedDates_FromAfterTo_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/occupied-dates?from=2027-06-10&to=2027-06-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
