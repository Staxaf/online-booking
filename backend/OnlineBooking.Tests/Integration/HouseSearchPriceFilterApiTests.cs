using System.Net;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for filtering house search results by price range (KAN-54).
/// </summary>
public class HouseSearchPriceFilterApiTests : IntegrationTestBase
{
    public HouseSearchPriceFilterApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task PriceFilter_ReturnsHousesInsideTheRange_InclusiveBoundaries()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Budget Room", basePrice: 50m);
        var lowerEdgeId = await CreateHouseAsync(owner, name: "Edge Low House", basePrice: 80m);
        var upperEdgeId = await CreateHouseAsync(owner, name: "Edge High House", basePrice: 120m);
        await CreateHouseAsync(owner, name: "Luxury Villa", basePrice: 300m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?minPrice=80&maxPrice=120");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(2, ids.Count);
        Assert.Contains(lowerEdgeId, ids);
        Assert.Contains(upperEdgeId, ids);
    }

    [Fact]
    public async Task PriceFilter_OnlyMinimum_ReturnsHousesAtOrAboveIt()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Budget Room", basePrice: 50m);
        var expensiveId = await CreateHouseAsync(owner, name: "Luxury Villa", basePrice: 300m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?minPrice=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Single(ids);
        Assert.Contains(expensiveId, ids);
    }

    [Fact]
    public async Task PriceFilter_OnlyMaximum_ReturnsHousesAtOrBelowIt()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var cheapId = await CreateHouseAsync(owner, name: "Budget Room", basePrice: 50m);
        await CreateHouseAsync(owner, name: "Luxury Villa", basePrice: 300m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?maxPrice=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Single(ids);
        Assert.Contains(cheapId, ids);
    }

    [Fact]
    public async Task PriceFilter_MinimumGreaterThanMaximum_IsRejected()
    {
        var response = await Client.GetAsync("/api/houses/search?minPrice=200&maxPrice=100");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined, body.RootElement.GetProperty("errors").GetProperty("minPrice").ValueKind);
    }

    [Theory]
    [InlineData("minPrice=-5")]
    [InlineData("maxPrice=-5")]
    public async Task PriceFilter_NegativeValues_AreRejected(string parameter)
    {
        var response = await Client.GetAsync($"/api/houses/search?{parameter}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined, body.RootElement.GetProperty("errors").GetProperty("minPrice").ValueKind);
    }

    [Fact]
    public async Task PriceFilter_NoHouseInsideTheRange_ReturnsEmptyResult()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Budget Room", basePrice: 50m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?minPrice=1000&maxPrice=2000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task PriceFilter_CombinesWithTheGuestsFilterAndSearchTerm()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Lakeside Cabin", basePrice: 50m, capacity: 2);
        var matchId = await CreateHouseAsync(owner, name: "Lakeside Lodge", basePrice: 100m, capacity: 8);
        await CreateHouseAsync(owner, name: "Lakeside Villa", basePrice: 300m, capacity: 8);

        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?q=lakeside&guests=5&minPrice=80&maxPrice=120");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Single(ids);
        Assert.Contains(matchId, ids);
    }
}
