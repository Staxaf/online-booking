using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Auth;

/// <summary>
/// Generates the JWT authentication credentials returned by the login endpoint.
/// The token carries the account identity and its role, which is what enables
/// role-based access control on protected endpoints.
/// </summary>
public interface ITokenService
{
    /// <summary>Creates a signed JWT for the given account.</summary>
    string CreateToken(AppUser user);

    /// <summary>Lifetime of created tokens, in minutes.</summary>
    int ExpiresInMinutes { get; }
}
