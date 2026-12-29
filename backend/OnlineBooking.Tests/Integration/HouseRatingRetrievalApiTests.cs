using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving the overall house rating (KAN-73).
/// </summary>
public class HouseRatingRetrievalApiTests : IntegrationTestBase
{
    public HouseRatingRetrievalApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    /// <summary>Creates a house and submits ratings with the given values through the API.</summary>
    private static async Task<(int HouseId, int OtherHouseId)> SeedRatedHouseAsync(
        CustomWebApplicationFactory factory,
        params int[] values)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Rated House");
        var otherHouseId = await CreateHouseAsync(owner, name: "Other House");

        foreach (var value in values)
        {
            var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
            var bookingId = await BookingSeed.SeedBookingForUserAsync(
                factory, houseId, email, "Confirmed",
                checkIn: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-6),
                checkOut: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3));
            var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/ratings", new
            {
                bookingId,
                value,
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        return (houseId, otherHouseId);
    }

    [Fact]
    public async Task GetRating_ReturnsTheAverageAndTheCount()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _) = await SeedRatedHouseAsync(factory, 5, 4);

        // No authentication: the rating is public.
        var response = await factory.CreateClient().GetAsync($"/api/houses/{houseId}/rating");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(houseId, body.RootElement.GetProperty("houseId").GetInt32());
        Assert.Equal(4.5m, body.RootElement.GetProperty("average").GetDecimal());
        Assert.Equal(2, body.RootElement.GetProperty("ratingsCount").GetInt32());
    }

    [Fact]
    public async Task GetRating_RoundsTheAverageToTwoDecimals()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _) = await SeedRatedHouseAsync(factory, 5, 4, 4);

        var response = await factory.CreateClient().GetAsync($"/api/houses/{houseId}/rating");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(4.33m, body.RootElement.GetProperty("average").GetDecimal());
        Assert.Equal(3, body.RootElement.GetProperty("ratingsCount").GetInt32());
    }

    [Fact]
    public async Task GetRating_SingleRating_ReturnsItAsTheAverage()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, _) = await SeedRatedHouseAsync(factory, 3);

        var response = await factory.CreateClient().GetAsync($"/api/houses/{houseId}/rating");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(3m, body.RootElement.GetProperty("average").GetDecimal());
        Assert.Equal(1, body.RootElement.GetProperty("ratingsCount").GetInt32());
    }

    [Fact]
    public async Task GetRating_HouseWithoutRatings_ReturnsZeros()
    {
        using var factory = new CustomWebApplicationFactory();
        var (houseId, otherHouseId) = await SeedRatedHouseAsync(factory, 5);

        // The other house has no ratings even though its sibling has one.
        var response = await factory.CreateClient().GetAsync($"/api/houses/{otherHouseId}/rating");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0m, body.RootElement.GetProperty("average").GetDecimal());
        Assert.Equal(0, body.RootElement.GetProperty("ratingsCount").GetInt32());
    }

    [Fact]
    public async Task GetRating_NonExistingHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/rating");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
