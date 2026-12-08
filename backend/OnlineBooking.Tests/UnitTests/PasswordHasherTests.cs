using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for secure password storage (KAN-24).
/// </summary>
public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Hash_Returns_Bcrypt_Hash_That_Differs_From_Plain_Text()
    {
        const string password = "Password123!";

        var hash = _hasher.Hash(password);

        Assert.NotEqual(password, hash);
        Assert.StartsWith("$2", hash); // bcrypt hash prefix ($2a/$2b...)
    }

    [Fact]
    public void Hash_Produces_Different_Hashes_For_The_Same_Password_Every_Time()
    {
        const string password = "Password123!";

        var first = _hasher.Hash(password);
        var second = _hasher.Hash(password);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Verify_Accepts_The_Correct_Password()
    {
        var hash = _hasher.Hash("Password123!");

        Assert.True(_hasher.Verify("Password123!", hash));
    }

    [Theory]
    [InlineData("password123!")]
    [InlineData("Password123")]
    [InlineData("")]
    [InlineData("wrong-password-entirely")]
    public void Verify_Rejects_Wrong_Passwords(string password)
    {
        var hash = _hasher.Hash("Password123!");

        Assert.False(_hasher.Verify(password, hash));
    }

    [Fact]
    public void Verify_Returns_False_For_Malformed_Hash()
    {
        Assert.False(_hasher.Verify("Password123!", "not-a-bcrypt-hash"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Hash_Rejects_Empty_Passwords(string? password)
    {
        Assert.Throws<ArgumentException>(() => _hasher.Hash(password!));
    }
}
