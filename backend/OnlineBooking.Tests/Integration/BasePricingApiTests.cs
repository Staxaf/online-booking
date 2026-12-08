using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for base house pricing (KAN-37): base price validation, currency storage and
/// returning prices with house information.
/// </summary>
public class BasePricingApiTests : IntegrationTestBase
{
    public BasePricingApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Create_WithBasePriceAndCurrency_ReturnsBothWithHouse()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsJsonAsync("/api/houses", new
        {
            name = "Priced House",
            description = "Priced description",
            location = "Pricing City",
            capacity = 2,
            basePrice = 120.50m,
            currency = "EUR",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(120.5m, body.RootElement.GetProperty("basePrice").GetDecimal());
        Assert.Equal("EUR", body.RootElement.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Create_DefaultsCurrencyToUsd()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsJsonAsync("/api/houses", new
        {
            name = "Default Currency House",
            description = "desc",
            location = "loc",
            capacity = 2,
            basePrice = 80m,
        });

        var body = await ReadJsonAsync(response);
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(99.999)]
    [InlineData(12.345)]
    public async Task Create_WithInvalidPrice_Returns400(double price)
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsJsonAsync("/api/houses", new
        {
            name = "Bad Price House",
            description = "desc",
            location = "loc",
            capacity = 2,
            basePrice = price,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("basePrice").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_WithInvalidCurrency_Returns400()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsJsonAsync("/api/houses", new
        {
            name = "Bad Currency House",
            description = "desc",
            location = "loc",
            capacity = 2,
            basePrice = 50m,
            currency = "DOLLARS",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("currency").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Update_CanChangeBasePriceAndCurrency_AsOwner()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client, name: "Repricing House", basePrice: 90m);

        var response = await client.PutAsJsonAsync($"/api/houses/{houseId}", new
        {
            basePrice = 150.75m,
            currency = "uah",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(150.75m, body.RootElement.GetProperty("basePrice").GetDecimal());
        Assert.Equal("UAH", body.RootElement.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Update_OfBasePriceByForeignOwner_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var other = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Foreign Priced House");

        var response = await other.PutAsJsonAsync($"/api/houses/{houseId}", new { basePrice = 1m });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Details_ReturnBasePriceAndCurrency()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Detail Price House", basePrice: 66.6m);

        var response = await Client.GetAsync($"/api/houses/{houseId}");

        var body = await ReadJsonAsync(response);
        Assert.Equal(66.6m, body.RootElement.GetProperty("basePrice").GetDecimal());
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());
    }
}
