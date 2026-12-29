using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for user login and token-based authentication (KAN-22).
/// </summary>
public class LoginApiTests : IntegrationTestBase
{
    public LoginApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokenAndUserWithRole()
    {
        var (email, password, _) = await RegisterUserAsync(Client, role: "Owner");

        var response = await Client.PostAsJsonAsync("/api/auth/login", new { email, password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("token").GetString()));
        Assert.True(body.RootElement.GetProperty("expiresInMinutes").GetInt32() > 0);
        Assert.Equal("Owner", body.RootElement.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal(email, body.RootElement.GetProperty("user").GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var (email, _, _) = await RegisterUserAsync(Client);

        var response = await Client.PostAsJsonAsync("/api/auth/login",
            new { email, password = "WrongPassword1!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithUnknownEmail_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = "unknown-user@example.com", password = "Password123!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithEmailInDifferentCase_Succeeds()
    {
        var (email, password, _) = await RegisterUserAsync(Client);

        var response = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = email.ToUpperInvariant(), password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithInvalidPayload_Returns400()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = "not-an-email", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Validation failed", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Login_DoesNotExposePasswordData()
    {
        var (email, password, _) = await RegisterUserAsync(Client);

        var response = await Client.PostAsJsonAsync("/api/auth/login", new { email, password });
        var raw = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("passwordHash", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(password, raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Me_WithValidToken_ReturnsCurrentUser()
    {
        using var client = await CreateAuthenticatedClientAsync(Factory, role: "Owner");

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Owner", body.RootElement.GetProperty("role").GetString());
        Assert.True(body.RootElement.GetProperty("id").GetInt32() > 0);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await Client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithGarbageToken_Returns401()
    {
        using var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "this-is-not-a-token");

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
