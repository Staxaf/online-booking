using System.Net;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the house search endpoint (KAN-51).
/// </summary>
public class HouseSearchApiTests : IntegrationTestBase
{
    public HouseSearchApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Search_WithoutParameters_ReturnsAllHouses()
    {
        // Dedicated factory so that the result count is exact.
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Seaside Cottage");
        await CreateHouseAsync(owner, name: "Mountain Hut");

        var response = await factory.CreateClient().GetAsync("/api/houses/search");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Search_FreeText_MatchesHousesByName()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Sunny Lakeside Cabin");
        await CreateHouseAsync(owner, name: "Mountain Hut");

        var response = await Client.GetAsync("/api/houses/search?q=lakeside");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("Sunny Lakeside Cabin", items[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Search_FreeText_MatchesHousesByDescription()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Cozy Attic");
        await CreateHouseAsync(owner, name: "Mountain Hut");

        var response = await Client.GetAsync("/api/houses/search?q=created by the test setup");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        // The default test description matches both houses; a term that only one house
        // carries narrows the result.
        Assert.True(body.RootElement.GetProperty("totalItems").GetInt32() >= 1);
        Assert.Contains("Cozy Attic", body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Search_FreeText_IsCaseInsensitive()
    {
        // Dedicated factory so that the result count is exact.
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Sunny Lakeside Cabin");
        await CreateHouseAsync(owner, name: "Mountain Hut");

        var response = await factory.CreateClient().GetAsync("/api/houses/search?q=LAKESIDE");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Search_NoMatch_ReturnsEmptyList()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Sunny Lakeside Cabin");

        var response = await Client.GetAsync("/api/houses/search?q=skyscraper");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(0, body.RootElement.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Search_ReturnsHouseCardsWithMainInformation()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Card House", basePrice: 88m, capacity: 6);

        var response = await Client.GetAsync("/api/houses/search?q=Card House");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var house = body.RootElement.GetProperty("items").EnumerateArray().First();

        Assert.Equal(houseId, house.GetProperty("id").GetInt32());
        Assert.Equal("Card House", house.GetProperty("name").GetString());
        Assert.Equal("A house created by the test setup.", house.GetProperty("description").GetString());
        Assert.Equal(6, house.GetProperty("capacity").GetInt32());
        Assert.Equal(88m, house.GetProperty("basePrice").GetDecimal());
        Assert.Equal("USD", house.GetProperty("currency").GetString());
        // A house without photos has no cover image.
        Assert.Equal(JsonValueKind.Null, house.GetProperty("primaryImageUrl").ValueKind);
    }

    [Fact]
    public async Task Search_IsPublicAndSupportsPagination()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        for (var i = 1; i <= 3; i++)
        {
            await CreateHouseAsync(owner, name: $"Search Page House {i}");
        }

        var client = factory.CreateClient();
        var response = await client.GetAsync("/api/houses/search?page=2&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(3, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
        Assert.False(body.RootElement.GetProperty("hasNext").GetBoolean());
    }
}
