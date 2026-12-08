namespace OnlineBooking.Api.Services;

/// <summary>
/// Hashes and verifies user passwords. Passwords are never stored or exposed as plain text:
/// only the bcrypt hash of a password is persisted.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Returns the bcrypt hash of the given plain-text password.</summary>
    string Hash(string password);

    /// <summary>Verifies a plain-text password against a stored bcrypt hash.</summary>
    bool Verify(string password, string hash);
}
