using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the house creation endpoint (KAN-26).
/// </summary>
public class HousesApiTests : IntegrationTestBase
{
    public HousesApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    public static object ValidHousePayload(decimal basePrice = 95.50m, int capacity = 4) => new
    {
        name = "Sunny Lakeside Cabin",
        description = "A cozy wooden cabin right at the lake shore with a fireplace and sauna.",
        location = "Lake View Road 12, Carpathians",
        capacity,
        basePrice,
    };

    [Fact]
    public async Task Create_AsOwner_Returns201AndHouse()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsJsonAsync("/api/houses", ValidHousePayload());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("id").GetInt32() > 0);
        Assert.Equal("Sunny Lakeside Cabin", body.RootElement.GetProperty("name").GetString());
        Assert.Equal(4, body.RootElement.GetProperty("capacity").GetInt32());
        Assert.Equal(95.5m, body.RootElement.GetProperty("basePrice").GetDecimal());
    }

    [Fact]
    public async Task Create_AssociatesHouseWithAuthenticatedOwner()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var me = await ReadJsonAsync(await client.GetAsync("/api/auth/me"));
        var ownerId = me.RootElement.GetProperty("id").GetInt32();

        var response = await client.PostAsJsonAsync("/api/houses", ValidHousePayload());
        var body = await ReadJsonAsync(response);

        Assert.Equal(ownerId, body.RootElement.GetProperty("ownerId").GetInt32());
    }

    [Fact]
    public async Task Create_AsGuest_Returns403()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Guest");

        var response = await client.PostAsJsonAsync("/api/houses", ValidHousePayload());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutAuthentication_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/houses", ValidHousePayload());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    public async Task Create_WithInvalidName_Returns400(string name)
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var payload = new
        {
            name,
            description = "Some description",
            location = "Somewhere",
            capacity = 2,
            basePrice = 50m,
        };
        var response = await client.PostAsJsonAsync("/api/houses", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("name").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_WithInvalidPrice_Returns400()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var payload = new
        {
            name = "Bad Price House",
            description = "desc",
            location = "loc",
            capacity = 2,
            basePrice = 0m,
        };
        var response = await client.PostAsJsonAsync("/api/houses", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("basePrice").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_WithInvalidCapacity_Returns400()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var payload = new
        {
            name = "Bad Capacity House",
            description = "desc",
            location = "loc",
            capacity = 0,
            basePrice = 50m,
        };
        var response = await client.PostAsJsonAsync("/api/houses", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("capacity").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Create_WithMissingFields_Returns400WithAllErrors()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsJsonAsync("/api/houses", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.GetProperty("name").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("description").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("location").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("capacity").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("basePrice").GetArrayLength() > 0);
    }
}
