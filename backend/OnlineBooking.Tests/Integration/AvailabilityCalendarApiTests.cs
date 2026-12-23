using System.Net;
using System.Net.Http.Json;
using OnlineBooking.Api.Models;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Tests of the house availability calendar API: every date of the requested period is
/// returned with a status derived from the pending and confirmed bookings of the house.
/// </summary>
public class AvailabilityCalendarApiTests : IntegrationTestBase
{
    public AvailabilityCalendarApiTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
    }

    [Fact]
    public async Task Calendar_HouseWithMixedBookings_ReturnsStatusOfEveryDate()
    {
        // Nights: pending covers 6/3 and 6/4; confirmed covers 6/6 and 6/7. The check-out
        // days (6/5 and 6/8) are not nights of any stay and stay available.
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Pending, new DateOnly(2027, 6, 3), new DateOnly(2027, 6, 5)),
            (BookingStatus.Confirmed, new DateOnly(2027, 6, 6), new DateOnly(2027, 6, 8)));

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/availability-calendar?from=2027-06-01&to=2027-06-09");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);

        Assert.Equal(house.Id, body.RootElement.GetProperty("houseId").GetInt32());
        Assert.Equal("2027-06-01", body.RootElement.GetProperty("from").GetString());
        Assert.Equal("2027-06-09", body.RootElement.GetProperty("to").GetString());

        var dates = body.RootElement.GetProperty("dates");
        Assert.Equal(9, dates.GetArrayLength());

        (string, string)[] expected =
        [
            ("2027-06-01", "available"),
            ("2027-06-02", "available"),
            ("2027-06-03", "occupied"),
            ("2027-06-04", "occupied"),
            ("2027-06-05", "available"),
            ("2027-06-06", "blocked"),
            ("2027-06-07", "blocked"),
            ("2027-06-08", "available"),
            ("2027-06-09", "available"),
        ];
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Item1, dates[i].GetProperty("date").GetString());
            Assert.Equal(expected[i].Item2, dates[i].GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task Calendar_HouseWithoutBookings_AllDatesAvailable()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/availability-calendar?from=2027-06-01&to=2027-06-03");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");

        Assert.Equal(3, dates.GetArrayLength());
        foreach (var date in dates.EnumerateArray())
        {
            Assert.Equal("available", date.GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task Calendar_CancelledBooking_DatesStayAvailable()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(
            Factory,
            (BookingStatus.Cancelled, new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 5)));

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/availability-calendar?from=2027-06-01&to=2027-06-05");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dates = (await ReadJsonAsync(response)).RootElement.GetProperty("dates");

        foreach (var date in dates.EnumerateArray())
        {
            Assert.Equal("available", date.GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task Calendar_UnknownHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/availability-calendar?from=2027-06-01&to=2027-06-05");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not found", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Calendar_MissingRange_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync($"/api/houses/{house.Id}/availability-calendar");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Calendar_FromAfterTo_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/availability-calendar?from=2027-06-10&to=2027-06-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Calendar_RangeTooLong_Returns400()
    {
        var house = await BookingSeed.SeedHouseWithBookingsAsync(Factory);

        var response = await Client.GetAsync(
            $"/api/houses/{house.Id}/availability-calendar?from=2026-01-01&to=2027-01-02");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("too long", body.RootElement.GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
    }
}
