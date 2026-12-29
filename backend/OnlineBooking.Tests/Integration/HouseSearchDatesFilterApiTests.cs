using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for filtering house search results by availability dates (KAN-53).
/// </summary>
public class HouseSearchDatesFilterApiTests : IntegrationTestBase
{
    public HouseSearchDatesFilterApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<(int OccupiedHouseId, int FreeHouseId)> SeedHousesWithBookingsAsync(
        CustomWebApplicationFactory factory,
        string status,
        DateOnly checkIn,
        DateOnly checkOut)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var occupiedHouseId = await CreateHouseAsync(owner, name: "Occupied House");
        var freeHouseId = await CreateHouseAsync(owner, name: "Free House");
        await BookingSeed.SeedBookingForHouseAsync(factory, occupiedHouseId, status, checkIn, checkOut);
        return (occupiedHouseId, freeHouseId);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Confirmed")]
    public async Task DatesFilter_ExcludesHousesOccupiedInThePeriod(string status)
    {
        using var factory = new CustomWebApplicationFactory();
        var (occupiedHouseId, freeHouseId) = await SeedHousesWithBookingsAsync(
            factory, status, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 15));

        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?checkIn=2027-03-12&checkOut=2027-03-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(freeHouseId, items[0].GetProperty("id").GetInt32());
        Assert.NotEqual(occupiedHouseId, items[0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task DatesFilter_CancelledBookings_LeaveDatesFree()
    {
        using var factory = new CustomWebApplicationFactory();
        var (occupiedHouseId, freeHouseId) = await SeedHousesWithBookingsAsync(
            factory, "Cancelled", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 15));

        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?checkIn=2027-03-12&checkOut=2027-03-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        // The cancelled booking does not occupy dates, so both houses are free.
        Assert.Equal(2, ids.Count);
        Assert.Contains(occupiedHouseId, ids);
        Assert.Contains(freeHouseId, ids);
    }

    [Fact]
    public async Task DatesFilter_HousePartiallyOccupied_IsExcluded()
    {
        // The booking covers only the last night of the searched period.
        using var factory = new CustomWebApplicationFactory();
        var (occupiedHouseId, freeHouseId) = await SeedHousesWithBookingsAsync(
            factory, "Confirmed", new DateOnly(2027, 3, 13), new DateOnly(2027, 3, 15));

        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?checkIn=2027-03-12&checkOut=2027-03-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(freeHouseId, ids);
        Assert.DoesNotContain(occupiedHouseId, ids);
    }

    [Fact]
    public async Task DatesFilter_CheckInOnTheCheckOutDayOfAnotherStay_IsAllowed()
    {
        // The boundary rule of the shared validation: a check-in on the check-out day of
        // another booking does not share a night with it, so the house stays in the result.
        using var factory = new CustomWebApplicationFactory();
        var (occupiedHouseId, freeHouseId) = await SeedHousesWithBookingsAsync(
            factory, "Confirmed", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 12));

        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?checkIn=2027-03-12&checkOut=2027-03-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(2, ids.Count);
        Assert.Contains(occupiedHouseId, ids);
        Assert.Contains(freeHouseId, ids);
    }

    [Fact]
    public async Task DatesFilter_MatchesTheBookingCreationAvailabilityRule()
    {
        // A house excluded by the filter cannot be booked for the same period either:
        // booking creation rejects the overlapping period for the occupied house.
        using var factory = new CustomWebApplicationFactory();
        var (occupiedHouseId, _) = await SeedHousesWithBookingsAsync(
            factory, "Pending", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 15));

        using var guest = await CreateAuthenticatedClientAsync(factory, role: "Guest");
        var bookingResponse = await guest.PostAsJsonAsync("/api/bookings", new
        {
            houseId = occupiedHouseId,
            checkIn = "2027-03-12",
            checkOut = "2027-03-14",
        });

        Assert.Equal(HttpStatusCode.Conflict, bookingResponse.StatusCode);
    }

    [Theory]
    [InlineData("2027-03-14", "2027-03-14")] // check-out equal to check-in
    [InlineData("2027-03-15", "2027-03-12")] // check-out before check-in
    public async Task DatesFilter_InvalidPeriodsAreRejected(string checkIn, string checkOut)
    {
        var response = await Client.GetAsync($"/api/houses/search?checkIn={checkIn}&checkOut={checkOut}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined, body.RootElement.GetProperty("errors").GetProperty("checkOut").ValueKind);
    }

    [Fact]
    public async Task DatesFilter_OnlyOneDate_IsRejected()
    {
        var response = await Client.GetAsync("/api/houses/search?checkIn=2027-03-12");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined, body.RootElement.GetProperty("errors").GetProperty("checkIn").ValueKind);
    }

    [Fact]
    public async Task DatesFilter_PastCheckIn_IsRejected()
    {
        var response = await Client.GetAsync("/api/houses/search?checkIn=2020-03-12&checkOut=2020-03-14");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined, body.RootElement.GetProperty("errors").GetProperty("checkIn").ValueKind);
    }

    [Fact]
    public async Task DatesFilter_CombinesWithTheGuestsFilterAndSearchTerm()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var smallFreeId = await CreateHouseAsync(owner, name: "Lakeside Cabin", capacity: 2);
        var bigOccupiedId = await CreateHouseAsync(owner, name: "Lakeside Lodge", capacity: 8);
        var bigFreeId = await CreateHouseAsync(owner, name: "Lakeside Villa", capacity: 8);
        await BookingSeed.SeedBookingForHouseAsync(
            factory, bigOccupiedId, "Confirmed", new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 15));

        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?q=lakeside&guests=5&checkIn=2027-03-12&checkOut=2027-03-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(bigFreeId, items[0].GetProperty("id").GetInt32());
    }
}
