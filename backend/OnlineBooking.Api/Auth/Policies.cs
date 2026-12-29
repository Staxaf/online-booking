namespace OnlineBooking.Api.Auth;

/// <summary>Well-known authorization policy names used with <c>[Authorize(Policy = ...)]</c>.</summary>
public static class Policies
{
    /// <summary>Only accounts with the <see cref="Roles.Owner"/> role pass this policy.</summary>
    public const string OwnerOnly = "OwnerOnly";

    /// <summary>Only accounts with the <see cref="Roles.Guest"/> role pass this policy.</summary>
    public const string GuestOnly = "GuestOnly";

    /// <summary>Only accounts with the <see cref="Roles.Admin"/> role pass this policy.</summary>
    public const string AdminOnly = "AdminOnly";
}
