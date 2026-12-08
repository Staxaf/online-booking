using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OnlineBooking.Tests.Integration;

/// <summary>
/// API tests for user registration (KAN-21).
/// </summary>
public class AuthApiTests : IntegrationTestBase
{
    public AuthApiTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private static object RegisterPayload(
        string name = "Illia Kostiuk",
        string email = "illia@example.com",
        string password = "Password123!",
        string? role = null) =>
        new { name, email, password, role };

    [Fact]
    public async Task Register_WithValidData_CreatesAccountAndReturns201()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register", RegisterPayload(role: "Owner"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("id").GetInt32() > 0);
        Assert.Equal("Illia Kostiuk", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("illia@example.com", body.RootElement.GetProperty("email").GetString());
        Assert.Equal("Owner", body.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Register_WithoutRole_AssignsGuestRole()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Guest One", email = "guest1@example.com", password = "Password123!" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Guest", body.RootElement.GetProperty("role").GetString());
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("OWNER")]
    public async Task Register_NormalizesRoleCasing(string role)
    {
        var email = $"caserole-{Guid.NewGuid():N}@example.com";
        var response = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Case Role", email, password = "Password123!", role });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Owner", body.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_Returns409()
    {
        var first = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "First", email = "dup@example.com", password = "Password123!" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Second", email = "dup@example.com", password = "Password123!" });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ReadJsonAsync(second);
        Assert.NotNull(body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Register_WithDuplicateEmailInDifferentCase_Returns409()
    {
        await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "First", email = "mixed@example.com", password = "Password123!" });

        var second = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Second", email = "MIXED@Example.com", password = "Password123!" });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-at.example.com")]
    [InlineData("missing-domain@")]
    public async Task Register_WithInvalidEmail_Returns400WithFieldErrors(string email)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Bad Email", email, password = "Password123!" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal("Validation failed", body.RootElement.GetProperty("message").GetString());
        Assert.True(body.RootElement.TryGetProperty("errors", out var errors));
        Assert.True(errors.GetProperty("email").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Register_WithWeakPassword_Returns400WithPasswordErrors()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Weak Pass", email = "weakpass@example.com", password = "nodigitshere" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await ReadJsonAsync(response);
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.GetProperty("password").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Register_WithMissingFields_Returns400WithAllFieldErrors()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await ReadJsonAsync(response);
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.GetProperty("name").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("email").GetArrayLength() > 0);
        Assert.True(errors.GetProperty("password").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Register_WithUnknownRole_Returns400()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Bad Role", email = "badrole@example.com", password = "Password123!", role = "Admin" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").GetProperty("role").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Register_NeverReturnsPasswordData()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register",
            new { name = "Secret Check", email = "secret@example.com", password = "Password123!" });

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Password123!", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", raw, StringComparison.OrdinalIgnoreCase);
    }
}
