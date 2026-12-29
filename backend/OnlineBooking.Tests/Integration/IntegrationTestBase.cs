using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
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

    /// <summary>Registers a new account with a unique e-mail address and returns its credentials.</summary>
    protected static async Task<(string Email, string Password, string Role)> RegisterUserAsync(
        HttpClient client,
        string role = "Guest",
        string password = "Password123!")
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { name = $"Test {role}", email, password, role });
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Test setup failed while registering a user: {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        return (email, password, role);
    }

    /// <summary>Logs in and returns the JWT token (or null when authentication failed).</summary>
    protected static async Task<string?> LoginAndGetTokenAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return null;
        }

        var body = await ReadJsonAsync(response);
        return body.RootElement.GetProperty("token").GetString();
    }

    /// <summary>Registers an account, logs in and returns a client with the Bearer token set.</summary>
    protected static async Task<HttpClient> CreateAuthenticatedClientAsync(
        CustomWebApplicationFactory factory,
        string role = "Guest")
    {
        var (client, _) = await CreateAuthenticatedClientWithEmailAsync(factory, role);
        return client;
    }

    /// <summary>
    /// Registers an account, logs in and returns a client with the Bearer token set together
    /// with the registered e-mail (used to attach seeded records to that exact account).
    /// </summary>
    protected static async Task<(HttpClient Client, string Email)> CreateAuthenticatedClientWithEmailAsync(
        CustomWebApplicationFactory factory,
        string role = "Guest")
    {
        var client = factory.CreateClient();
        var (email, password, _) = await RegisterUserAsync(client, role);
        var token = await LoginAndGetTokenAsync(client, email, password);
        Assert.False(string.IsNullOrWhiteSpace(token));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, email);
    }

    /// <summary>
    /// Provisions an administrator account directly in the database (registration never
    /// creates admins) and returns a logged-in client for the management endpoints.
    /// </summary>
    protected static async Task<HttpClient> CreateAdminClientAsync(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var email = $"admin-{Guid.NewGuid():N}@example.com";
        db.Users.Add(new AppUser
        {
            Name = "Test Admin",
            Email = email,
            PasswordHash = passwordHasher.Hash("Password123!"),
            Role = Roles.Admin,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = await LoginAndGetTokenAsync(client, email, "Password123!");
        Assert.False(string.IsNullOrWhiteSpace(token));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Creates a house through the API (the client must be an authenticated owner) and returns its id.</summary>
    protected static async Task<int> CreateHouseAsync(
        HttpClient ownerClient,
        string name = "Test House",
        decimal basePrice = 95.5m,
        int capacity = 4)
    {
        var payload = new
        {
            name,
            description = "A house created by the test setup.",
            location = "Test Location 1",
            capacity,
            basePrice,
        };
        var response = await ownerClient.PostAsJsonAsync("/api/houses", payload);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Test setup failed while creating a house: {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        var body = await ReadJsonAsync(response);
        return body.RootElement.GetProperty("id").GetInt32();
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
