using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for retrieving house images (KAN-59).
/// </summary>
public class ImageListApiTests : IntegrationTestBase
{
    public ImageListApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static readonly byte[] PngBytes =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89,
    };

    private static async Task<int> UploadAsync(HttpClient client, int houseId, string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(PngBytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", fileName);

        var response = await client.PostAsync($"/api/houses/{houseId}/images", form);
        var body = await ReadJsonAsync(response);
        return body.RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task List_IsPublic_And_ReturnsImagesWithUrlsAndFlags()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        await UploadAsync(client, houseId, "one.png");
        await UploadAsync(client, houseId, "two.png");

        // Unauthenticated request: photos are public information.
        var response = await Client.GetAsync($"/api/houses/{houseId}/images");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal(2, body.RootElement.GetArrayLength());
        Assert.All(body.RootElement.EnumerateArray(), image =>
        {
            Assert.StartsWith("/uploads/", image.GetProperty("url").GetString());
            Assert.True(image.GetProperty("id").GetInt32() > 0);
        });
    }

    [Fact]
    public async Task List_OrdersPrimaryFirstThenUploadOrder()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var firstId = await UploadAsync(client, houseId, "first.png");   // first => primary
        var secondId = await UploadAsync(client, houseId, "second.png");
        var thirdId = await UploadAsync(client, houseId, "third.png");

        var body = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}/images"));

        var ids = body.RootElement.EnumerateArray().Select(image => image.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(new[] { firstId, secondId, thirdId }, ids);
        Assert.True(body.RootElement[0].GetProperty("isPrimary").GetBoolean());
        Assert.False(body.RootElement[1].GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task List_EmptyForHousesWithoutImages()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var response = await Client.GetAsync($"/api/houses/{houseId}/images");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(0, body.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task List_NonExistingHouse_Returns404()
    {
        var response = await Client.GetAsync("/api/houses/999999/images");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_AfterDeletingThePrimaryImage_ShowsThePromotedOneAsPrimary()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var firstId = await UploadAsync(client, houseId, "first.png");   // primary
        var secondId = await UploadAsync(client, houseId, "second.png");

        await client.DeleteAsync($"/api/houses/{houseId}/images/{firstId}");

        var body = await ReadJsonAsync(await Client.GetAsync($"/api/houses/{houseId}/images"));
        Assert.Single(body.RootElement.EnumerateArray());
        Assert.Equal(secondId, body.RootElement[0].GetProperty("id").GetInt32());
        Assert.True(body.RootElement[0].GetProperty("isPrimary").GetBoolean());
    }
}
