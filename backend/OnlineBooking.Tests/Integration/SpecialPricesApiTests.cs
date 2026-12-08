using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for special prices of specific dates (KAN-38): creation, overlap prevention,
/// update, removal and access control.
/// </summary>
public class SpecialPricesApiTests : IntegrationTestBase
{
    public SpecialPricesApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static object Payload(string start, string end, decimal price) =>
        new { startDate = start, endDate = end, price };

    private async Task<int> CreateHouseAsync()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        return await CreateHouseAsync(owner, name: "Special Price House");
    }

    [Fact]
    public async Task Create_WithValidRange_Returns201()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner, name: "Special House");

        var response = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-24", "2026-12-26", 150m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("id").GetInt32() > 0);
        Assert.Equal("2026-12-24", body.RootElement.GetProperty("startDate").GetString());
        Assert.Equal("2026-12-26", body.RootElement.GetProperty("endDate").GetString());
        Assert.Equal(150m, body.RootElement.GetProperty("price").GetDecimal());
        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Create_SingleDateRange_IsAllowed()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-25", "2026-12-25", 199m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithEndDateBeforeStartDate_Returns400()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-26", "2026-12-24", 150m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("endDate").GetArrayLength() > 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(99.999)]
    public async Task Create_WithInvalidPrice_Returns400(double price)
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-24", "2026-12-26", (decimal)price));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("price").GetArrayLength() > 0);
    }

    [Theory]
    [InlineData("2026-12-24", "2026-12-27", "exact range inside existing")]     // fully inside existing
    [InlineData("2026-12-26", "2026-12-29", "partial tail overlap")]            // overlaps tail
    [InlineData("2026-12-22", "2026-12-25", "partial head overlap")]            // overlaps head
    [InlineData("2026-12-23", "2026-12-31", "engulfs existing")]                // engulfing range
    [InlineData("2026-12-26", "2026-12-26", "one day inside existing")]
    public async Task Create_OverlappingExistingRange_Returns409(string start, string end, string _)
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var first = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-24", "2026-12-27", 150m));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload(start, end, 180m));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Create_AdjacentNonOverlappingRange_IsAllowed()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var first = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-24", "2026-12-26", 150m));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        // Starts right after the first range ends.
        var second = await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-27", "2026-12-30", 160m));

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Fact]
    public async Task Create_ForNonExistingHouse_Returns404()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await owner.PostAsJsonAsync("/api/houses/999999/special-prices",
            Payload("2026-12-24", "2026-12-26", 150m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_ForHouseOfAnotherOwner_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var other = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await other.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-24", "2026-12-26", 150m));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsGuest_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var guest = await CreateAuthenticatedClientAsync(Factory, role: "Guest");
        var houseId = await CreateHouseAsync(owner);

        var response = await guest.PostAsJsonAsync($"/api/houses/{houseId}/special-prices",
            Payload("2026-12-24", "2026-12-26", 150m));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutAuthentication_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/houses/1/special-prices",
            Payload("2026-12-24", "2026-12-26", 150m));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_ReturnsSpecialPricesOfTheHouse()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices", Payload("2026-12-24", "2026-12-26", 150m));
        await owner.PostAsJsonAsync($"/api/houses/{houseId}/special-prices", Payload("2027-01-01", "2027-01-03", 200m));

        var response = await owner.GetAsync($"/api/houses/{houseId}/special-prices");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetArrayLength());
        Assert.Equal("2026-12-24", body.RootElement[0].GetProperty("startDate").GetString());
    }

    [Fact]
    public async Task Update_ChangesRangeAndPrice()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var created = await ReadJsonAsync(await owner.PostAsJsonAsync(
            $"/api/houses/{houseId}/special-prices", Payload("2026-12-24", "2026-12-26", 150m)));
        var id = created.RootElement.GetProperty("id").GetInt32();

        var response = await owner.PutAsJsonAsync($"/api/houses/{houseId}/special-prices/{id}",
            Payload("2026-12-20", "2026-12-30", 175m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("2026-12-20", body.RootElement.GetProperty("startDate").GetString());
        Assert.Equal("2026-12-30", body.RootElement.GetProperty("endDate").GetString());
        Assert.Equal(175m, body.RootElement.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task Update_OwnRange_ShouldNotSelfConflict()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var created = await ReadJsonAsync(await owner.PostAsJsonAsync(
            $"/api/houses/{houseId}/special-prices", Payload("2026-12-24", "2026-12-26", 150m)));
        var id = created.RootElement.GetProperty("id").GetInt32();

        // Re-saving the same range must not conflict with itself.
        var response = await owner.PutAsJsonAsync($"/api/houses/{houseId}/special-prices/{id}",
            Payload("2026-12-24", "2026-12-26", 155m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Update_NonExistingSpecialPrice_Returns404()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await owner.PutAsJsonAsync($"/api/houses/{houseId}/special-prices/999999",
            Payload("2026-12-24", "2026-12-26", 150m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesSpecialPrice()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var created = await ReadJsonAsync(await owner.PostAsJsonAsync(
            $"/api/houses/{houseId}/special-prices", Payload("2026-12-24", "2026-12-26", 150m)));
        var id = created.RootElement.GetProperty("id").GetInt32();

        var response = await owner.DeleteAsync($"/api/houses/{houseId}/special-prices/{id}");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var list = await ReadJsonAsync(await owner.GetAsync($"/api/houses/{houseId}/special-prices"));
        Assert.Equal(0, list.RootElement.GetArrayLength());

        // Second delete reports the entry as gone.
        var second = await owner.DeleteAsync($"/api/houses/{houseId}/special-prices/{id}");
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
    }
}
