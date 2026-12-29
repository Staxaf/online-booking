using System.Net;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for sorting house search results by price (KAN-55).
/// </summary>
public class HouseSearchPriceSortingApiTests : IntegrationTestBase
{
    public HouseSearchPriceSortingApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task PriceSorting_Ascending_OrdersHousesByNightlyPrice()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Expensive Villa", basePrice: 300m);
        await CreateHouseAsync(owner, name: "Cheap Room", basePrice: 50m);
        await CreateHouseAsync(owner, name: "Mid Cabin", basePrice: 120m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?sortBy=price&sortDir=asc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var prices = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("basePrice").GetDecimal()).ToList();
        Assert.Equal(new[] { 50m, 120m, 300m }, prices);
    }

    [Fact]
    public async Task PriceSorting_Descending_OrdersHousesByNightlyPrice()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Expensive Villa", basePrice: 300m);
        await CreateHouseAsync(owner, name: "Cheap Room", basePrice: 50m);
        await CreateHouseAsync(owner, name: "Mid Cabin", basePrice: 120m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?sortBy=price&sortDir=desc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var prices = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("basePrice").GetDecimal()).ToList();
        Assert.Equal(new[] { 300m, 120m, 50m }, prices);
    }

    [Fact]
    public async Task PriceSorting_DirectionDefaultsToAscending()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Expensive Villa", basePrice: 300m);
        await CreateHouseAsync(owner, name: "Cheap Room", basePrice: 50m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?sortBy=price");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var prices = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("basePrice").GetDecimal()).ToList();
        Assert.Equal(new[] { 50m, 300m }, prices);
    }

    [Fact]
    public async Task PriceSorting_EqualPrices_StayInStableIdentifierOrder()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        var firstId = await CreateHouseAsync(owner, name: "Same Price A", basePrice: 100m);
        var secondId = await CreateHouseAsync(owner, name: "Same Price B", basePrice: 100m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?sortBy=price&sortDir=asc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var ids = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(new[] { firstId, secondId }, ids);
    }

    [Theory]
    [InlineData("sortBy=name")]
    [InlineData("sortBy=price&sortDir=sideways")]
    [InlineData("sortDir=asc")]
    public async Task PriceSorting_InvalidValues_AreRejected(string parameters)
    {
        var response = await Client.GetAsync($"/api/houses/search?{parameters}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Null, body.RootElement.GetProperty("message").ValueKind);
    }

    [Fact]
    public async Task PriceSorting_IsCaseInsensitiveOnTheFieldAndDirection()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Expensive Villa", basePrice: 300m);
        await CreateHouseAsync(owner, name: "Cheap Room", basePrice: 50m);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?sortBy=PRICE&sortDir=DESC");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var prices = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("basePrice").GetDecimal()).ToList();
        Assert.Equal(new[] { 300m, 50m }, prices);
    }

    [Fact]
    public async Task PriceSorting_CombinesWithFilters_AndIsAppliedBeforePagination()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Cheap Cabin", basePrice: 50m, capacity: 2);
        await CreateHouseAsync(owner, name: "Mid Lodge", basePrice: 100m, capacity: 8);
        await CreateHouseAsync(owner, name: "Mid Villa", basePrice: 150m, capacity: 8);
        await CreateHouseAsync(owner, name: "Expensive Estate", basePrice: 400m, capacity: 8);

        // The guests filter drops the cheap cabin; sorting then orders the rest before the
        // page slice is taken, so the first page starts with the cheapest of them.
        var response = await factory.CreateClient().GetAsync(
            "/api/houses/search?guests=5&minPrice=80&sortBy=price&sortDir=asc&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var prices = body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("basePrice").GetDecimal()).ToList();
        Assert.Equal(new[] { 100m, 150m }, prices);
        Assert.Equal(3, body.RootElement.GetProperty("totalItems").GetInt32());
    }
}
