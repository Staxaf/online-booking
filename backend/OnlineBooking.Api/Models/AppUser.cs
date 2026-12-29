namespace OnlineBooking.Api.Models;

/// <summary>
/// An account of the platform. Every account has one of the roles defined in
/// <see cref="Auth.Roles"/>: <c>Guest</c> (books houses) or <c>Owner</c> (manages own houses).
/// </summary>
public class AppUser
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>Display name shown to other users.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Unique email address used to sign in. Stored lower-cased.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Bcrypt hash of the account password. Plain-text passwords are never stored.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Role of the account: <see cref="Auth.Roles.Guest"/> or <see cref="Auth.Roles.Owner"/>.</summary>
    public string Role { get; set; } = Auth.Roles.Guest;

    /// <summary>UTC moment the account was created.</summary>
    public DateTime CreatedAt { get; set; }
}
