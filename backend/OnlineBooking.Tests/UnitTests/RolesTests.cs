using OnlineBooking.Api.Auth;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for the role model (KAN-25).
/// </summary>
public class RolesTests
{
    [Theory]
    [InlineData(Roles.Guest)]
    [InlineData(Roles.Owner)]
    [InlineData("guest")]
    [InlineData("OWNER")]
    public void Known_Roles_Are_Valid(string role)
    {
        Assert.True(Roles.IsValid(role));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Admin")]
    [InlineData("Superowner")]
    public void Unknown_Roles_Are_Invalid(string? role)
    {
        Assert.False(Roles.IsValid(role));
    }

    [Theory]
    [InlineData("guest", Roles.Guest)]
    [InlineData("OWNER", Roles.Owner)]
    [InlineData("Owner", Roles.Owner)]
    public void Normalize_Returns_Canonical_Role(string input, string expected)
    {
        Assert.Equal(expected, Roles.Normalize(input));
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("")]
    [InlineData(null)]
    public void Normalize_Returns_Null_For_Unknown_Roles(string? input)
    {
        Assert.Null(Roles.Normalize(input));
    }

    [Fact]
    public void Allowed_Contains_Exactly_Guest_And_Owner()
    {
        Assert.Equal(new[] { Roles.Guest, Roles.Owner }, Roles.Allowed);
    }
}
