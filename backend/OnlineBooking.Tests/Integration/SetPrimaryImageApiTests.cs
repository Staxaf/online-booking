using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for selecting the primary (cover) image of a house (KAN-60).
/// </summary>
public class SetPrimaryImageApiTests : IntegrationTestBase
{
    public SetPrimaryImageApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static readonly byte[] PngBytes =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89,
    };

    /// <summary>Uploads an image and returns its id and stored URL.</summary>
    private static async Task<(int Id, string Url)> UploadAsync(HttpClient client, int houseId, string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(PngBytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", fileName);

        var response = await client.PostAsync($"/api/houses/{houseId}/images", form);
        var body = await ReadJsonAsync(response);
        return (body.RootElement.GetProperty("id").GetInt32(), body.RootElement.GetProperty("url").GetString()!);
    }

    [Fact]
    public async Task SetPrimary_AsOwner_PromotesImageAndReturnsIt()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        await UploadAsync(client, houseId, "first.png");   // becomes primary automatically
        var secondId = (await UploadAsync(client, houseId, "second.png")).Id;

        var response = await client.PostAsync($"/api/houses/{houseId}/images/{secondId}/primary", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(secondId, body.RootElement.GetProperty("id").GetInt32());
        Assert.True(body.RootElement.GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task SetPrimary_DemotesThePreviousPrimaryImage()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var firstId = (await UploadAsync(client, houseId, "first.png")).Id;   // primary
        var secondId = (await UploadAsync(client, houseId, "second.png")).Id;
        var thirdId = (await UploadAsync(client, houseId, "third.png")).Id;

        await client.PostAsync($"/api/houses/{houseId}/images/{secondId}/primary", null);

        var body = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}/images"));
        var primaryCount = body.RootElement.EnumerateArray()
            .Count(image => image.GetProperty("isPrimary").GetBoolean());
        Assert.Equal(1, primaryCount);

        var byId = body.RootElement.EnumerateArray()
            .ToDictionary(image => image.GetProperty("id").GetInt32());
        Assert.True(byId[secondId].GetProperty("isPrimary").GetBoolean());
        Assert.False(byId[firstId].GetProperty("isPrimary").GetBoolean());
        Assert.False(byId[thirdId].GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task SetPrimary_ChangesTheCoverUrlOfHouseDetails()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var (_, firstUrl) = await UploadAsync(client, houseId, "first.png");
        var (secondId, secondUrl) = await UploadAsync(client, houseId, "second.png");

        // The first uploaded image is the cover image before the change.
        var before = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}"));
        Assert.Equal(firstUrl, before.RootElement.GetProperty("primaryImageUrl").GetString());

        await client.PostAsync($"/api/houses/{houseId}/images/{secondId}/primary", null);

        var after = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}"));
        Assert.Equal(secondUrl, after.RootElement.GetProperty("primaryImageUrl").GetString());
    }

    [Fact]
    public async Task SetPrimary_IsReflectedInHouseLists()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var (secondId, secondUrl) = await UploadAsync(client, houseId, "cover.png");

        await client.PostAsync($"/api/houses/{houseId}/images/{secondId}/primary", null);

        // Public list of all houses.
        var all = await ReadJsonAsync(await Client.GetAsync("/api/houses"));
        var inAll = all.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt32() == houseId);
        Assert.Equal(secondUrl, inAll.GetProperty("primaryImageUrl").GetString());

        // The owner's own list.
        var mine = await ReadJsonAsync(await client.GetAsync("/api/houses/mine"));
        var inMine = mine.RootElement.EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt32() == houseId);
        Assert.Equal(secondUrl, inMine.GetProperty("primaryImageUrl").GetString());
    }

    [Fact]
    public async Task Houses_WithoutImages_HaveNullCoverUrl()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var detail = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}"));
        Assert.Equal(JsonValueKind.Null, detail.RootElement.GetProperty("primaryImageUrl").ValueKind);

        var all = await ReadJsonAsync(await Client.GetAsync("/api/houses"));
        var inAll = all.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt32() == houseId);
        Assert.Equal(JsonValueKind.Null, inAll.GetProperty("primaryImageUrl").ValueKind);
    }

    [Fact]
    public async Task SetPrimary_OnTheCurrentPrimaryImage_StillSucceeds()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var firstId = (await UploadAsync(client, houseId, "only.png")).Id;   // already primary

        var response = await client.PostAsync($"/api/houses/{houseId}/images/{firstId}/primary", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}/images"));
        Assert.True(body.RootElement[0].GetProperty("isPrimary").GetBoolean());
        Assert.Equal(1, body.RootElement.EnumerateArray()
            .Count(image => image.GetProperty("isPrimary").GetBoolean()));
    }

    [Fact]
    public async Task SetPrimary_WithoutAuthentication_Returns401()
    {
        var response = await Client.PostAsync("/api/houses/1/images/1/primary", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SetPrimary_AsGuest_Returns403()
    {
        using var ownerClient = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(ownerClient);
        var imageId = (await UploadAsync(ownerClient, houseId, "photo.png")).Id;

        using var guestClient = await CreateAuthenticatedClientAsync(Factory, role: "Guest");

        var response = await guestClient.PostAsync($"/api/houses/{houseId}/images/{imageId}/primary", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SetPrimary_ByAnotherOwner_Returns403()
    {
        using var ownerClient = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(ownerClient);
        var imageId = (await UploadAsync(ownerClient, houseId, "photo.png")).Id;

        using var otherOwner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await otherOwner.PostAsync($"/api/houses/{houseId}/images/{imageId}/primary", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SetPrimary_NonExistingHouse_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsync("/api/houses/999999/images/1/primary", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetPrimary_NonExistingImage_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var response = await client.PostAsync($"/api/houses/{houseId}/images/999999/primary", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
