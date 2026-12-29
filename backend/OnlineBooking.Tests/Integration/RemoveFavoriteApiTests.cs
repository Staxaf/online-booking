using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for removing houses from the user's favorites (KAN-76).
/// </summary>
public class RemoveFavoriteApiTests : IntegrationTestBase
{
    public RemoveFavoriteApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Remove_DeletesTheHouseFromTheFavoritesList()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Unfavorited House");
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        await guest.PostAsJsonAsync("/api/favorites", new { houseId });

        var response = await guest.DeleteAsync($"/api/favorites/{houseId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // The favorites list no longer contains the house.
        var list = await ReadJsonAsync(await guest.GetAsync("/api/favorites"));
        Assert.Equal(0, list.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Remove_OnlyDeletesTheRequestedHouse()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var keptHouseId = await CreateHouseAsync(owner, name: "Kept House");
        var removedHouseId = await CreateHouseAsync(owner, name: "Removed House");
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        await guest.PostAsJsonAsync("/api/favorites", new { houseId = keptHouseId });
        await guest.PostAsJsonAsync("/api/favorites", new { houseId = removedHouseId });

        await guest.DeleteAsync($"/api/favorites/{removedHouseId}");

        var list = await ReadJsonAsync(await guest.GetAsync("/api/favorites"));
        var ids = list.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Equal([keptHouseId], ids);
    }

    [Fact]
    public async Task Remove_NotFavoritedHouse_Returns404()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.DeleteAsync($"/api/favorites/{houseId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("not in your favorites", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Remove_CannotModifyOtherUsersFavorites()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (firstGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var (secondGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        await firstGuest.PostAsJsonAsync("/api/favorites", new { houseId });

        // The second user does not have the house favorited, so the removal is a 404 for
        // them — and the first user's list stays untouched.
        var response = await secondGuest.DeleteAsync($"/api/favorites/{houseId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var list = await ReadJsonAsync(await firstGuest.GetAsync("/api/favorites"));
        Assert.Equal(1, list.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Remove_Twice_Returns404TheSecondTime()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        await guest.PostAsJsonAsync("/api/favorites", new { houseId });

        var first = await guest.DeleteAsync($"/api/favorites/{houseId}");
        var second = await guest.DeleteAsync($"/api/favorites/{houseId}");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
    }

    [Fact]
    public async Task Remove_Unauthenticated_Returns401()
    {
        var response = await Client.DeleteAsync("/api/favorites/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Remove_HouseCanBeFavoritedAgainAfterRemoval()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        await guest.PostAsJsonAsync("/api/favorites", new { houseId });
        await guest.DeleteAsync($"/api/favorites/{houseId}");

        var again = await guest.PostAsJsonAsync("/api/favorites", new { houseId });

        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }
}
