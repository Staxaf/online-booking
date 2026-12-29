using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for the house image upload endpoint (KAN-57).
/// </summary>
public class ImageUploadApiTests : IntegrationTestBase
{
    public ImageUploadApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    /// <summary>A minimal valid PNG file header (content does not need to be a real image here).</summary>
    private static readonly byte[] PngBytes =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, // PNG signature
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, // IHDR chunk start
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, // 1x1 image
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89,
    };

    private static MultipartFormDataContent ImageForm(byte[] content, string fileName = "photo.png")
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    [Fact]
    public async Task Upload_AsOwner_Returns201WithUrlAndPrimaryFlag()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client, name: "Photo House");

        var response = await client.PostAsync($"/api/houses/{houseId}/images", ImageForm(PngBytes));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("id").GetInt32() > 0);
        Assert.StartsWith("/uploads/", body.RootElement.GetProperty("url").GetString());
        Assert.Equal("photo.png", body.RootElement.GetProperty("fileName").GetString());
        Assert.True(body.RootElement.GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task Upload_SecondImage_IsNotPrimary()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        await client.PostAsync($"/api/houses/{houseId}/images", ImageForm(PngBytes, "first.png"));
        var response = await client.PostAsync($"/api/houses/{houseId}/images", ImageForm(PngBytes, "second.png"));

        var body = await ReadJsonAsync(response);
        Assert.False(body.RootElement.GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task Upload_ReturnedImageIsServedUnderItsUrl()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var upload = await ReadJsonAsync(
            await client.PostAsync($"/api/houses/{houseId}/images", ImageForm(PngBytes)));
        var url = upload.RootElement.GetProperty("url").GetString()!;

        var fileResponse = await Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, fileResponse.StatusCode);
        var bytes = await fileResponse.Content.ReadAsByteArrayAsync();
        Assert.Equal(PngBytes.Length, bytes.Length);
    }

    [Theory]
    [InlineData("file.txt", "text/plain")]
    [InlineData("file.exe", "application/octet-stream")]
    [InlineData("noextension", "application/octet-stream")]
    public async Task Upload_UnsupportedType_Returns400(string fileName, string contentType)
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(new byte[] { 1, 2, 3, 4 });
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(content, "file", fileName);

        var response = await client.PostAsync($"/api/houses/{houseId}/images", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("type", body.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Upload_TooLargeFile_Returns400()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        var oversized = new byte[5 * 1024 * 1024 + 1];
        var response = await client.PostAsync($"/api/houses/{houseId}/images",
            ImageForm(oversized, "big.png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("large", body.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Upload_MissingFilePart_Returns400()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        // A well-formed multipart request that simply does not contain the file part.
        var form = new MultipartFormDataContent();
        form.Add(new StringContent("no file here"), "note");

        var response = await client.PostAsync($"/api/houses/{houseId}/images", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("No file", body.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Upload_EmptyMultipartBody_Returns400WithNoFileMessage()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(client);

        // A multipart request without any part at all: no file was uploaded either way.
        var response = await client.PostAsync($"/api/houses/{houseId}/images",
            new MultipartFormDataContent());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Contains("No file", body.RootElement.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Upload_ForNonExistingHouse_Returns404()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.PostAsync("/api/houses/999999/images", ImageForm(PngBytes));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Upload_ForHouseOfAnotherOwner_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var other = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        var houseId = await CreateHouseAsync(owner);

        var response = await other.PostAsync($"/api/houses/{houseId}/images", ImageForm(PngBytes));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upload_AsGuest_Returns403()
    {
        using var owner = await CreateAuthenticatedClientAsync(Factory, role: "Owner");
        using var guest = await CreateAuthenticatedClientAsync(Factory, role: "Guest");
        var houseId = await CreateHouseAsync(owner);

        var response = await guest.PostAsync($"/api/houses/{houseId}/images", ImageForm(PngBytes));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upload_WithoutAuthentication_Returns401()
    {
        var response = await Client.PostAsync("/api/houses/1/images", ImageForm(PngBytes));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
