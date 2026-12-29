using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the house deletion endpoint (KAN-28).
/// </summary>
public class HouseDeleteApiTests : IntegrationTestBase
{
    public HouseDeleteApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Delete_OwnHouse_Returns204()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client, name: "Doomed House");

        var response = await client.DeleteAsync($"/api/houses/{houseId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovedHouseIsReallyGone()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client, name: "Delete Twice House");

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/houses/{houseId}")).StatusCode);

        // A second DELETE (and updates) report the house as not found.
        var second = await client.DeleteAsync($"/api/houses/{houseId}");
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
    }

    [Fact]
    public async Task Delete_HouseOfAnotherOwner_Returns403()
    {
        using var firstOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var secondOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(firstOwner, name: "Protected House");

        var response = await secondOwner.DeleteAsync($"/api/houses/{houseId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Delete_NonExistingHouse_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.DeleteAsync("/api/houses/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_AsGuest_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var guest = await CreateAuthenticatedClientAsync(Factory, role: "Guest");
        var houseId = await CreateHouseAsync(owner);

        var response = await guest.DeleteAsync($"/api/houses/{houseId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Delete_WithoutAuthentication_Returns401()
    {
        var response = await Client.DeleteAsync("/api/houses/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
