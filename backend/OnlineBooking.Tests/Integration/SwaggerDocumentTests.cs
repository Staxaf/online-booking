using System.Net;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Guards the Swagger document generation. Swashbuckle must be able to describe every
/// action of the API — including the multipart image upload — in OpenAPI; otherwise the
/// Swagger UI fails with "Failed to load API definition" only at runtime.
/// </summary>
public class SwaggerDocumentTests : IntegrationTestBase
{
    public SwaggerDocumentTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task SwaggerDocument_IsGeneratedForAllActions()
    {
        var response = await Client.GetAsync("/swagger/v1/swagger.json");

        // Generation aborts with a 500 as soon as one action cannot be described,
        // so a 200 proves that every controller action is covered by the document.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = await ReadJsonAsync(response);
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/houses").ValueKind != JsonValueKind.Undefined);
        Assert.True(paths.GetProperty("/api/auth/login").ValueKind != JsonValueKind.Undefined);
        Assert.True(paths.GetProperty("/api/houses/{houseId}/images").ValueKind != JsonValueKind.Undefined);
    }

    [Fact]
    public async Task SwaggerDocument_DescribesImageUploadAsMultipartFormWithBinaryFileField()
    {
        var response = await Client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = await ReadJsonAsync(response);
        var upload = document.RootElement.GetProperty("paths")
            .GetProperty("/api/houses/{houseId}/images")
            .GetProperty("post");

        var schema = upload.GetProperty("requestBody")
            .GetProperty("content")
            .GetProperty("multipart/form-data")
            .GetProperty("schema");

        // The form schema may be inlined or referenced; resolve either shape.
        JsonElement properties;
        if (schema.TryGetProperty("$ref", out var reference))
        {
            var schemaName = reference.GetString()!.Replace("#/components/schemas/", string.Empty);
            properties = document.RootElement.GetProperty("components").GetProperty("schemas")
                .GetProperty(schemaName).GetProperty("properties");
        }
        else
        {
            properties = schema.GetProperty("properties");
        }

        // The file field is named after the form model property; form binding is
        // case-insensitive, so compare the field name ignoring case.
        var fileField = default(JsonElement);
        foreach (var property in properties.EnumerateObject())
        {
            if (string.Equals(property.Name, "file", StringComparison.OrdinalIgnoreCase))
            {
                fileField = property.Value;
            }
        }

        Assert.True(fileField.ValueKind != JsonValueKind.Undefined, "The upload form must contain a file field.");
        Assert.Equal("binary", fileField.GetProperty("format").GetString());
    }
}
