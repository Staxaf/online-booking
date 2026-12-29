using System.Security.Claims;

namespace OnlineBooking.Api.Auth;

/// <summary>
/// Helpers to read the identity of the authenticated user from the JWT claims.
/// </summary>
public static class UserClaimsExtensions
{
    /// <summary>Returns the id of the authenticated user, or null when the token carries no valid id.</summary>
    public static int? GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : null;
    }
}
