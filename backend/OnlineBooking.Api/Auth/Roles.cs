namespace OnlineBooking.Api.Auth;

/// <summary>
/// The user roles supported by the platform. Role values are stored in the database and are
/// part of every authentication response and JWT token, and are used by role-based access control.
/// </summary>
public static class Roles
{
    /// <summary>A guest books houses.</summary>
    public const string Guest = "Guest";

    /// <summary>An owner manages their own houses (create, edit, delete, pricing, photos).</summary>
    public const string Owner = "Owner";

    /// <summary>An administrator manages platform-level entities such as promo codes.</summary>
    public const string Admin = "Admin";

    /// <summary>All role values accepted by the API.</summary>
    public static readonly string[] Allowed = { Guest, Owner, Admin };

    /// <summary>The roles a new account can register with; administrators are provisioned, not registered.</summary>
    public static readonly string[] SelfRegistration = { Guest, Owner };

    /// <summary>Checks whether the given value is a known role (case-insensitive).</summary>
    public static bool IsValid(string? role) =>
        role is not null && Allowed.Contains(role, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the canonical (exact-case) role value, or <c>null</c> for unknown roles.</summary>
    public static string? Normalize(string? role) =>
        Allowed.FirstOrDefault(allowed => string.Equals(allowed, role, StringComparison.OrdinalIgnoreCase));

    /// <summary>The default role for newly registered accounts.</summary>
    public const string Default = Guest;
}
