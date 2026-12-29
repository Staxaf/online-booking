using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Contracts;

/// <summary>Login request payload.</summary>
public sealed class LoginRequest
{
    /// <summary>Email address of an existing account.</summary>
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Email must be a valid email address.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Password of the account.</summary>
    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = string.Empty;
}
