using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Data;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for adding houses to the user's favorites (KAN-74).
/// </summary>
public class AddFavoriteApiTests : IntegrationTestBase
{
    public AddFavoriteApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static async Task<int> CountFavoritesAsync(CustomWebApplicationFactory factory, int userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.FavoriteHouses.CountAsync(favorite => favorite.UserId == userId);
    }

    private static async Task<int> GetUserIdAsync(CustomWebApplicationFactory factory, string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(user => user.Email == email);
        return user.Id;
    }

    [Fact]
    public async Task Add_SavesTheHouseInTheUsersFavorites()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Favorite House");
        var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/favorites", new { houseId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(houseId, body.RootElement.GetProperty("houseId").GetInt32());
        Assert.True(body.RootElement.GetProperty("createdAt").GetDateTime() <= DateTime.UtcNow);

        var userId = await GetUserIdAsync(factory, email);
        Assert.Equal(1, await CountFavoritesAsync(factory, userId));
    }

    [Fact]
    public async Task Add_Unauthenticated_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/favorites", new { houseId = 1 });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Add_NonExistingHouse_Returns404()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/favorites", new { houseId = 999999 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Add_AlreadyFavoritedHouse_Returns409WithoutDuplicates()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (guest, email) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var first = await guest.PostAsJsonAsync("/api/favorites", new { houseId });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await guest.PostAsJsonAsync("/api/favorites", new { houseId });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.Contains("already in your favorites", body.RootElement.GetProperty("message").GetString());

        var userId = await GetUserIdAsync(factory, email);
        Assert.Equal(1, await CountFavoritesAsync(factory, userId));
    }

    [Fact]
    public async Task Add_SameHouseCanBeFavoritedByDifferentUsers()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var (firstGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");
        var (secondGuest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var first = await firstGuest.PostAsJsonAsync("/api/favorites", new { houseId });
        var second = await secondGuest.PostAsJsonAsync("/api/favorites", new { houseId });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Fact]
    public async Task Add_InvalidHouseId_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/favorites", new { houseId = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Add_MissingHouseId_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        var (guest, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role: "Guest");

        var response = await guest.PostAsJsonAsync("/api/favorites", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
