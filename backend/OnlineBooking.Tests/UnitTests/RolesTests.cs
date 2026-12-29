using OnlineBooking.Api.Auth;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for the role model (KAN-25), extended with the administrator role (KAN-95).
/// </summary>
public class RolesTests
{
    [Theory]
    [InlineData(Roles.Guest)]
    [InlineData(Roles.Owner)]
    [InlineData(Roles.Admin)]
    [InlineData("guest")]
    [InlineData("OWNER")]
    [InlineData("admin")]
    public void Known_Roles_Are_Valid(string role)
    {
        Assert.True(Roles.IsValid(role));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Superowner")]
    [InlineData("Administrator")]
    public void Unknown_Roles_Are_Invalid(string? role)
    {
        Assert.False(Roles.IsValid(role));
    }

    [Theory]
    [InlineData("guest", Roles.Guest)]
    [InlineData("OWNER", Roles.Owner)]
    [InlineData("Owner", Roles.Owner)]
    [InlineData("ADMIN", Roles.Admin)]
    public void Normalize_Returns_Canonical_Role(string input, string expected)
    {
        Assert.Equal(expected, Roles.Normalize(input));
    }

    [Theory]
    [InlineData("administrator")]
    [InlineData("")]
    [InlineData(null)]
    public void Normalize_Returns_Null_For_Unknown_Roles(string? input)
    {
        Assert.Null(Roles.Normalize(input));
    }

    [Fact]
    public void Allowed_Contains_Exactly_Guest_Owner_And_Admin()
    {
        Assert.Equal(new[] { Roles.Guest, Roles.Owner, Roles.Admin }, Roles.Allowed);
    }

    [Fact]
    public void Self_Registration_Never_Includes_Admin()
    {
        Assert.DoesNotContain(Roles.Admin, Roles.SelfRegistration);
    }
}
