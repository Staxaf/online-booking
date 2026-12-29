using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving daily house prices (KAN-39).
/// </summary>
public class DailyPricesApiTests : IntegrationTestBase
{
    public DailyPricesApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task DailyPrices_Return_Effective_Price_For_Every_Date()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Daily Prices House", basePrice: 100m);

        // Special price for two dates of the requested range.
        await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            new { startDate = "2026-12-25", endDate = "2026-12-26", price = 150m });

        // Unauthenticated request: daily prices are public.
        var response = await Client.GetAsync($"/api/houses/{houseId}/daily-prices?from=2026-12-24&to=2026-12-27");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());

        var days = body.RootElement.GetProperty("days");
        Assert.Equal(4, days.GetArrayLength());

        Assert.Equal("2026-12-24", days[0].GetProperty("date").GetString());
        Assert.Equal(100m, days[0].GetProperty("price").GetDecimal());
        Assert.False(days[0].GetProperty("isSpecial").GetBoolean());

        Assert.Equal(150m, days[1].GetProperty("price").GetDecimal());
        Assert.True(days[1].GetProperty("isSpecial").GetBoolean());

        Assert.Equal(150m, days[2].GetProperty("price").GetDecimal());
        Assert.True(days[2].GetProperty("isSpecial").GetBoolean());

        Assert.Equal(100m, days[3].GetProperty("price").GetDecimal());
        Assert.False(days[3].GetProperty("isSpecial").GetBoolean());
    }

    [Fact]
    public async Task DailyPrices_SingleDayRange_Works()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 75m);

        var response = await Client.GetAsync($"/api/houses/{houseId}/daily-prices?from=2026-12-24&to=2026-12-24");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("days").GetArrayLength());
        Assert.Equal(75m, body.RootElement.GetProperty("days")[0].GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task DailyPrices_MissingRangeParameters_Returns400()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await Client.GetAsync($"/api/houses/{houseId}/daily-prices");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotNull(body.RootElement.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("2026-12-27", "2026-12-24")] // end before start
    [InlineData("2026-12-24", "bad-date")]   // invalid date format
    public async Task DailyPrices_InvalidRange_Returns400(string from, string to)
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await Client.GetAsync($"/api/houses/{houseId}/daily-prices?from={from}&to={to}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DailyPrices_RangeTooLong_Returns400()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await Client.GetAsync($"/api/houses/{houseId}/daily-prices?from=2026-01-01&to=2028-01-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DailyPrices_NonExistingHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/daily-prices?from=2026-12-24&to=2026-12-26");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
