using System.Net;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving house details (KAN-30).
/// </summary>
public class HouseDetailsApiTests : IntegrationTestBase
{
    public HouseDetailsApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task GetById_ReturnsHouseDetailsWithPublicOwnerInfo()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Detail House");

        // Unauthenticated request: house details are public.
        var response = await Client.GetAsync($"/api/houses/{houseId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal("Detail House", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("Test Location 1", body.RootElement.GetProperty("location").GetString());
        Assert.Equal(4, body.RootElement.GetProperty("capacity").GetInt32());
        Assert.Equal(95.5m, body.RootElement.GetProperty("basePrice").GetDecimal());

        // Only public owner information: display name, no e-mail or other private data.
        var ownerInfo = body.RootElement.GetProperty("owner");
        Assert.Equal("Test Owner", ownerInfo.GetProperty("name").GetString());
        Assert.True(ownerInfo.GetProperty("id").GetInt32() > 0);
    }

    [Fact]
    public async Task GetById_DoesNotExposeOwnerPrivateData()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await Client.GetAsync($"/api/houses/{houseId}");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("@example.com", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetById_NonExistingHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotNull(body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task GetById_InvalidId_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/not-an-id");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
