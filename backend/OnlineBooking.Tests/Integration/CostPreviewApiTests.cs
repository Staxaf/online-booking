using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the total accommodation cost calculation (KAN-68).
/// </summary>
public class CostPreviewApiTests : IntegrationTestBase
{
    public CostPreviewApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task CostPreview_ReturnsTotalWithPerNightBreakdown()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Cost Preview House", basePrice: 100m);

        await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            new { startDate = "2026-12-25", endDate = "2026-12-26", price = 150m });

        // Unauthenticated request: the cost preview is public.
        var response = await Client.GetAsync(
            $"/api/houses/{houseId}/cost-preview?checkIn=2026-12-24&checkOut=2026-12-28");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal(4, body.RootElement.GetProperty("nightsCount").GetInt32());
        Assert.Equal(500m, body.RootElement.GetProperty("total").GetDecimal());
        Assert.Equal(500m, body.RootElement.GetProperty("baseTotal").GetDecimal());
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());

        var nights = body.RootElement.GetProperty("nights");
        Assert.Equal(4, nights.GetArrayLength());
        Assert.Equal(150m, nights[1].GetProperty("price").GetDecimal());
        Assert.True(nights[1].GetProperty("isSpecial").GetBoolean());
    }

    [Fact]
    public async Task CostPreview_SingleNightStay()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 85m);

        var response = await Client.GetAsync(
            $"/api/houses/{houseId}/cost-preview?checkIn=2026-12-24&checkOut=2026-12-25");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("nightsCount").GetInt32());
        Assert.Equal(85m, body.RootElement.GetProperty("total").GetDecimal());
    }

    [Theory]
    [InlineData("2026-12-24", "")]           // missing check-out
    [InlineData("", "2026-12-26")]            // missing check-in
    [InlineData("2026-12-26", "2026-12-26")] // check-out equal to check-in
    [InlineData("2026-12-28", "2026-12-26")] // check-out before check-in
    public async Task CostPreview_InvalidPeriod_Returns400(string checkIn, string checkOut)
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await Client.GetAsync(
            $"/api/houses/{houseId}/cost-preview?checkIn={checkIn}&checkOut={checkOut}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.NotNull(body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task CostPreview_NonExistingHouse_Returns404()
    {
        var response = await Client.GetAsync(
            "/api/houses/999999/cost-preview?checkIn=2026-12-24&checkOut=2026-12-26");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CostPreview_StaysConsistentWithDailyPrices()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, basePrice: 90m);
        await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            new { startDate = "2026-12-25", endDate = "2026-12-26", price = 120m });

        var cost = await ReadJsonAsync(await Client.GetAsync(
            $"/api/houses/{houseId}/cost-preview?checkIn=2026-12-24&checkOut=2026-12-28"));
        var daily = await ReadJsonAsync(await Client.GetAsync(
            $"/api/houses/{houseId}/daily-prices?from=2026-12-24&to=2026-12-27"));

        var costNights = cost.RootElement.GetProperty("nights");
        var dailyDays = daily.RootElement.GetProperty("days");
        Assert.Equal(dailyDays.GetArrayLength(), costNights.GetArrayLength());

        for (var i = 0; i < costNights.GetArrayLength(); i++)
        {
            Assert.Equal(
                dailyDays[i].GetProperty("price").GetDecimal(),
                costNights[i].GetProperty("price").GetDecimal());
        }

        var expectedTotal = dailyDays.EnumerateArray().Sum(day => day.GetProperty("price").GetDecimal());
        Assert.Equal(expectedTotal, cost.RootElement.GetProperty("total").GetDecimal());
    }
}
