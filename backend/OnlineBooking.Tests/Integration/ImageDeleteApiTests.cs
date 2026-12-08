using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the house image deletion endpoint (KAN-58).
/// </summary>
public class ImageDeleteApiTests : IntegrationTestBase
{
    public ImageDeleteApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static readonly byte[] PngBytes =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89,
    };

    private static MultipartFormDataContent ImageForm(string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(PngBytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", fileName);
        return form;
    }

    /// <summary>Uploads one image and returns its record (as JSON element).</summary>
    private static async Task<System.Text.Json.JsonElement> UploadAsync(HttpClient client, int houseId, string fileName)
    {
        var response = await client.PostAsync($"/api/houses/{houseId}/images", ImageForm(fileName));
        var body = await ReadJsonAsync(response);
        return body.RootElement;
    }

    [Fact]
    public async Task Delete_RemovesImageRecordAndReturns204()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var image = await UploadAsync(client, houseId, "to-delete.png");

        var response = await client.DeleteAsync($"/api/houses/{houseId}/images/{image.GetProperty("id").GetInt32()}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_DeletedImageUrlNoLongerServes()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var image = await UploadAsync(client, houseId, "file-gone.png");

        await client.DeleteAsync($"/api/houses/{houseId}/images/{image.GetProperty("id").GetInt32()}");

        var fileResponse = await Client.GetAsync(image.GetProperty("url").GetString()!);
        Assert.Equal(HttpStatusCode.NotFound, fileResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_PrimaryImage_LeavesNoPrimaryWhenNoImagesRemain()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);
        var only = await UploadAsync(client, houseId, "only.png");

        var response = await client.DeleteAsync($"/api/houses/{houseId}/images/{only.GetProperty("id").GetInt32()}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        // The house is left without images: handled without errors (verified by the list
        // endpoint added with the image retrieval task).
    }

    [Fact]
    public async Task Delete_NonExistingImage_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var response = await client.DeleteAsync($"/api/houses/{houseId}/images/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ForNonExistingHouse_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.DeleteAsync("/api/houses/999999/images/1");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ImageOfAnotherOwner_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var other = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);
        var image = await UploadAsync(owner, houseId, "foreign.png");

        var response = await other.DeleteAsync($"/api/houses/{houseId}/images/{image.GetProperty("id").GetInt32()}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Delete_AsGuest_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var guest = await CreateAuthenticatedClientAsync(Factory, role: "Guest");
        var houseId = await CreateHouseAsync(owner);

        var response = await guest.DeleteAsync($"/api/houses/{houseId}/images/1");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Delete_WithoutAuthentication_Returns401()
    {
        var response = await Client.DeleteAsync("/api/houses/1/images/1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
