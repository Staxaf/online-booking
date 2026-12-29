using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Auth;
using OnlineBooking.Api.Validation;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Registration request payload. Field-level validation rules live on the DTO itself so that
/// every registration request is validated consistently.
/// </summary>
public sealed class RegisterRequest
{
    /// <summary>Display name of the new account.</summary>
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Email address used to sign in.</summary>
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Email must be a valid email address.")]
    [StringLength(254, ErrorMessage = "Email must not exceed 254 characters.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Plain password; it is hashed before storage.</summary>
    [Required(ErrorMessage = "Password is required.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 128 characters.")]
    [PasswordStrength]
    public string Password { get; set; } = string.Empty;

    /// <summary>Requested role: "Guest" or "Owner" (case-insensitive). Defaults to "Guest" when omitted; administrator accounts are provisioned, not registered.</summary>
    [ValidRole(Roles.Guest, Roles.Owner)]
    public string? Role { get; set; }
}
