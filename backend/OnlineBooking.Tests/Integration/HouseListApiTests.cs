using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving all houses (KAN-29).
/// </summary>
public class HouseListApiTests : IntegrationTestBase
{
    public HouseListApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task GetAll_IsPublicAndReturnsHousesWithMainInformation()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Catalog House");

        // No authentication token on the request: the catalog is public.
        var response = await Client.GetAsync("/api/houses");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        var items = body.RootElement.GetProperty("items");
        Assert.True(items.GetArrayLength() >= 1);

        var house = items.EnumerateArray().First(item => item.GetProperty("name").GetString() == "Catalog House");
        Assert.Equal("Test Location 1", house.GetProperty("location").GetString());
        Assert.Equal(4, house.GetProperty("capacity").GetInt32());
        Assert.True(house.GetProperty("basePrice").GetDecimal() > 0);
    }

    [Fact]
    public async Task GetAll_EmptyDatabase_ReturnsEmptyList()
    {
        // Dedicated factory: this test must not see houses created by sibling tests.
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/houses");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task GetAll_ReturnsHousesPaginated()
    {
        // Dedicated factory so that the pagination numbers are exact.
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        for (var i = 1; i <= 3; i++)
        {
            await CreateHouseAsync(owner, name: $"Page House {i}");
        }

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/houses?page=1&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
        Assert.True(body.RootElement.GetProperty("hasNext").GetBoolean());

        var secondPage = await Client.GetAsync("/api/houses?page=2&pageSize=2");
        var secondBody = await ReadJsonAsync(secondPage);
        Assert.Equal(1, secondBody.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(secondBody.RootElement.GetProperty("hasNext").GetBoolean());
    }

    [Fact]
    public async Task GetAll_DefaultsPageAndPageSize()
    {
        var response = await Client.GetAsync("/api/houses");

        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task GetAll_InvalidPaginationValues_FallBackToDefaults()
    {
        var response = await Client.GetAsync("/api/houses?page=0&pageSize=0");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task GetAll_ReturnsNewestHousesFirst()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        await CreateHouseAsync(owner, name: "First Created");
        await CreateHouseAsync(owner, name: "Second Created");

        var body = await ReadJsonAsync(await Client.GetAsync("/api/houses"));
        var names = body.RootElement.GetProperty("items")
            .EnumerateArray()
            .Select(item => item.GetProperty("name").GetString())
            .Take(2)
            .ToList();

        Assert.Equal("Second Created", names[0]);
    }
}
