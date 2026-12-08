using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the house update endpoint (KAN-27).
/// </summary>
public class HouseUpdateApiTests : IntegrationTestBase
{
    public HouseUpdateApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Update_OwnHouse_Returns200WithUpdatedFields()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client, name: "Old Name", basePrice: 80m);

        var response = await client.PutAsJsonAsync($"/api/houses/{houseId}",
            new { name = "New Name", description = "New description", basePrice = 120.5m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal("New Name", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("New description", body.RootElement.GetProperty("description").GetString());
        Assert.Equal(120.5m, body.RootElement.GetProperty("basePrice").GetDecimal());
    }

    [Fact]
    public async Task Update_PartialRequest_KeepsOmittedFields()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client, name: "Keep Fields", basePrice: 60m);

        var response = await client.PutAsJsonAsync($"/api/houses/{houseId}", new { capacity = 6 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Keep Fields", body.RootElement.GetProperty("name").GetString());
        Assert.Equal(6, body.RootElement.GetProperty("capacity").GetInt32());
        Assert.Equal(60m, body.RootElement.GetProperty("basePrice").GetDecimal());
    }

    [Fact]
    public async Task Update_HouseOfAnotherOwner_Returns403()
    {
        using var firstOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var secondOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var houseId = await CreateHouseAsync(firstOwner, name: "Foreign House");

        var response = await secondOwner.PutAsJsonAsync($"/api/houses/{houseId}", new { name = "Hijacked Name" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Update_NonExistingHouse_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PutAsJsonAsync("/api/houses/999999", new { name = "Ghost House" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_AsGuest_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var guest = await CreateAuthenticatedClientAsync(Factory, role: "Guest");
        var houseId = await CreateHouseAsync(owner);

        var response = await guest.PutAsJsonAsync($"/api/houses/{houseId}", new { name = "Guest Edit" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Update_WithoutAuthentication_Returns401()
    {
        var response = await Client.PutAsJsonAsync("/api/houses/1", new { name = "Anonymous Edit" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Update_InvalidData_Returns400()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var response = await client.PutAsJsonAsync($"/api/houses/{houseId}", new { basePrice = -5m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("basePrice").GetArrayLength() > 0);
    }
}
