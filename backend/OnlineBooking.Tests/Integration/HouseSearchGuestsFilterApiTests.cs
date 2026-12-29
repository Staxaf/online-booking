using System.Net;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for filtering house search results by guest capacity (KAN-52).
/// </summary>
public class HouseSearchGuestsFilterApiTests : IntegrationTestBase
{
    public HouseSearchGuestsFilterApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task GuestsFilter_ReturnsOnlyHousesThatAccommodateTheRequestedCount()
    {
        // Dedicated factory so that the result set is exact.
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Compact Studio", capacity: 2);
        await CreateHouseAsync(owner, name: "Family House", capacity: 6);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?guests=4");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("Family House", items[0].GetProperty("name").GetString());
        Assert.Equal(6, items[0].GetProperty("capacity").GetInt32());
    }

    [Fact]
    public async Task GuestsFilter_ExcludesHousesWithSmallerCapacity()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Compact Studio", capacity: 2);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?guests=3");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GuestsFilter_NonPositiveValues_AreRejected(int guests)
    {
        var response = await Client.GetAsync($"/api/houses/search?guests={guests}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotEqual(JsonValueKind.Undefined, body.RootElement.GetProperty("errors").GetProperty("guests").ValueKind);
    }

    [Fact]
    public async Task GuestsFilter_NonNumericValue_IsRejected()
    {
        var response = await Client.GetAsync("/api/houses/search?guests=many");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GuestsFilter_CombinesWithTheFreeTextSearch()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Lakeside Cabin", capacity: 2);
        await CreateHouseAsync(owner, name: "Lakeside Lodge", capacity: 8);
        await CreateHouseAsync(owner, name: "City Apartment", capacity: 8);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?q=lakeside&guests=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("Lakeside Lodge", items[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task GuestsFilter_NoHouseFits_ReturnsEmptyResult()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Family House", capacity: 6);

        var response = await factory.CreateClient().GetAsync("/api/houses/search?guests=20");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }
}
