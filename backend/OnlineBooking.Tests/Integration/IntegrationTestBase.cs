using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// Shared helpers for the API integration tests: an HTTP client against the in-memory app
/// plus JSON reading utilities with the web (camelCase) defaults.
/// </summary>
public abstract class IntegrationTestBase : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected CustomWebApplicationFactory Factory { get; }

    protected HttpClient Client { get; }

    protected IntegrationTestBase(CustomWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient();
    }

    /// <summary>Sends a JSON POST request and returns the response message.</summary>
    protected static Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string uri, object payload) =>
        client.PostAsJsonAsync(uri, payload);

    /// <summary>Reads the response body as JSON.</summary>
    protected static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        var stream = await response.Content.ReadAsStreamAsync();
        return await JsonDocument.ParseAsync(stream);
    }

    /// <summary>Deserializes the response body to the given type with web (camelCase) defaults.</summary>
    protected static async Task<T?> ReadAsAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions);
}
