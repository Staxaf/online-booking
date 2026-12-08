using System.Net;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving the houses of the authenticated owner (KAN-31).
/// </summary>
public class OwnerHousesApiTests : IntegrationTestBase
{
    public OwnerHousesApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Mine_ReturnsOnlyHousesOfTheAuthenticatedOwner()
    {
        using var firstOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var secondOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        await CreateHouseAsync(firstOwner, name: "First Owner House 1");
        await CreateHouseAsync(firstOwner, name: "First Owner House 2");
        await CreateHouseAsync(secondOwner, name: "Second Owner House");

        var response = await firstOwner.GetAsync("/api/houses/mine");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        var items = body.RootElement.EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.StartsWith("First Owner House", item.GetProperty("name").GetString()));
        Assert.DoesNotContain(items, item => item.GetProperty("name").GetString() == "Second Owner House");
    }

    [Fact]
    public async Task Mine_EmptyWhenOwnerHasNoHouses()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await owner.GetAsync("/api/houses/mine");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task Mine_AsGuest_Returns403()
    {
        using var guest = await CreateAuthenticatedClientAsync(Factory, role: "Guest");

        var response = await guest.GetAsync("/api/houses/mine");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mine_WithoutAuthentication_Returns401()
    {
        var response = await Client.GetAsync("/api/houses/mine");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
