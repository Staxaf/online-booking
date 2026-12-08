namespace OnlineBooking.Api.Services;

/// <summary>
/// Bcrypt implementation of <see cref="IPasswordHasher"/>. Bcrypt applies a per-hash random
/// salt and an adaptive work factor, so the same password produces different hashes and
/// brute-forcing stored hashes stays expensive.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    /// <summary>Bcrypt work factor (2^WorkFactor hashing rounds). 11 is a reasonable 2025-era default.</summary>
    public const int WorkFactor = 11;

    /// <inheritdoc />
    public string Hash(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Password must not be empty.", nameof(password));
        }

        return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    /// <inheritdoc />
    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // A malformed hash can never match a real password.
            return false;
        }
    }
}
