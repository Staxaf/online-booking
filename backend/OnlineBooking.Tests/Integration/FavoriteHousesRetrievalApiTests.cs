using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving the user's favorite houses (KAN-75).
/// </summary>
public class FavoriteHousesRetrievalApiTests : IntegrationTestBase
{
    public FavoriteHousesRetrievalApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<HttpClient> SeedUserWithFavoritesAsync(
        CustomWebApplicationFactory factory,
        int houseCount)
    {
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        for (var i = 1; i <= houseCount; i++)
        {
            var houseId = await CreateHouseAsync(owner, name: $"Favorite House {i}", basePrice: 90m + i);
            var response = await guest.PostAsJsonAsync("/api/favorites", new { houseId });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        return guest;
    }

    [Fact]
    public async Task GetMine_ReturnsTheUsersFavoriteHousesWithHouseInformation()
    {
        using var factory = new CustomWebApplicationFactory();
        var guest = await SeedUserWithFavoritesAsync(factory, houseCount: 2);

        var response = await guest.GetAsync("/api/favorites");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());

        foreach (var house in items.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(house.GetProperty("name").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(house.GetProperty("description").GetString()));
            Assert.True(house.GetProperty("basePrice").GetDecimal() > 0);
            Assert.True(house.GetProperty("capacity").GetInt32() > 0);
        }
    }

    [Fact]
    public async Task GetMine_ReturnsOnlyTheAuthenticatedUsersFavorites()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Shared House");

        // Two users favorite different houses; each list must contain only its own.
        var (firstGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var (secondGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var firstHouseId = await CreateHouseAsync(owner, name: "First House");
        var secondHouseId = await CreateHouseAsync(owner, name: "Second House");
        await firstGuest.PostAsJsonAsync("/api/favorites", new { houseId = firstHouseId });
        await secondGuest.PostAsJsonAsync("/api/favorites", new { houseId = secondHouseId });

        var firstList = await ReadJsonAsync(await firstGuest.GetAsync("/api/favorites"));
        var secondList = await ReadJsonAsync(await secondGuest.GetAsync("/api/favorites"));

        var firstIds = firstList.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        var secondIds = secondList.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();

        Assert.Equal([firstHouseId], firstIds);
        Assert.Equal([secondHouseId], secondIds);
        Assert.DoesNotContain(firstHouseId, secondIds);
    }

    [Fact]
    public async Task GetMine_SupportsPagination()
    {
        using var factory = new CustomWebApplicationFactory();
        var guest = await SeedUserWithFavoritesAsync(factory, houseCount: 3);

        var response = await guest.GetAsync("/api/favorites?page=2&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(3, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task GetMine_UserWithoutFavorites_ReturnsEmptyList()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.GetAsync("/api/favorites");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task GetMine_Unauthenticated_Returns401()
    {
        var response = await Client.GetAsync("/api/favorites");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
