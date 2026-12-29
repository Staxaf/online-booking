using System.Net;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the pagination behaviour of the house search results (KAN-56): metadata,
/// defaults and caps, empty pages beyond the last one and a stable order between pages.
/// </summary>
public class HouseSearchPaginationApiTests : IntegrationTestBase
{
    public HouseSearchPaginationApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Pagination_DefaultsToFirstPageWithTwentyItems()
    {
        // 21 houses: the default page size (20) leaves one house for the second page.
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        for (var i = 1; i <= 21; i++)
        {
            await CreateHouseAsync(owner, name: $"Pagination House {i:00}");
        }

        var response = await factory.CreateClient().GetAsync("/api/houses/search");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(20, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(21, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("totalPages").GetInt32());
        Assert.True(body.RootElement.GetProperty("hasNext").GetBoolean());
    }

    [Fact]
    public async Task Pagination_BeyondTheLastPage_ReturnsAnEmptyListWithoutError()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Single House");

        var response = await factory.CreateClient().GetAsync("/api/houses/search?page=5&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(5, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("totalPages").GetInt32());
        Assert.False(body.RootElement.GetProperty("hasNext").GetBoolean());
    }

    [Fact]
    public async Task Pagination_InvalidValues_AreReplacedByDefaults()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Single House");

        var response = await factory.CreateClient().GetAsync("/api/houses/search?page=0&pageSize=-5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Pagination_PageSizeIsCappedAtOneHundred()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "Single House");

        var response = await factory.CreateClient().GetAsync("/api/houses/search?pageSize=5000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(100, body.RootElement.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Pagination_ConsecutivePagesCoverEveryHouseExactlyOnceInStableOrder()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        for (var i = 1; i <= 5; i++)
        {
            await CreateHouseAsync(owner, name: $"Stable Order House {i}");
        }

        var client = factory.CreateClient();

        var all = await ReadPageIdsAsync(client, "/api/houses/search?pageSize=100");
        var firstPage = await ReadPageIdsAsync(client, "/api/houses/search?page=1&pageSize=2");
        var secondPage = await ReadPageIdsAsync(client, "/api/houses/search?page=2&pageSize=2");
        var thirdPage = await ReadPageIdsAsync(client, "/api/houses/search?page=3&pageSize=2");

        // The three pages partition the full result exactly, without gaps or repeats.
        Assert.Equal(all, firstPage.Concat(secondPage).Concat(thirdPage));
        Assert.Equal(5, all.Count);
        Assert.Equal(2, firstPage.Count);
        Assert.Equal(2, secondPage.Count);
        Assert.Equal(1, thirdPage.Count);
    }

    [Fact]
    public async Task Pagination_StaysStableWithPriceSortingAcrossPages()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = await CreateAuthenticatedClientAsync(factory, role: "Owner");
        await CreateHouseAsync(owner, name: "House E", basePrice: 500m);
        await CreateHouseAsync(owner, name: "House A", basePrice: 100m);
        await CreateHouseAsync(owner, name: "House C", basePrice: 300m);
        await CreateHouseAsync(owner, name: "House B", basePrice: 200m);
        await CreateHouseAsync(owner, name: "House D", basePrice: 400m);

        var client = factory.CreateClient();

        var all = await ReadPagePricesAsync(client, "/api/houses/search?sortBy=price&sortDir=asc&pageSize=100");
        var paged = new List<decimal>();
        for (var page = 1; page <= 3; page++)
        {
            paged.AddRange(await ReadPagePricesAsync(client,
                $"/api/houses/search?sortBy=price&sortDir=asc&page={page}&pageSize=2"));
        }

        Assert.Equal(new[] { 100m, 200m, 300m, 400m, 500m }, all);
        Assert.Equal(all, paged);
    }

    private static async Task<List<int>> ReadPageIdsAsync(HttpClient client, string uri)
    {
        var response = await client.GetAsync(uri);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        return body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32())
            .ToList();
    }

    private static async Task<List<decimal>> ReadPagePricesAsync(HttpClient client, string uri)
    {
        var response = await client.GetAsync(uri);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        return body.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("basePrice").GetDecimal())
            .ToList();
    }
}
