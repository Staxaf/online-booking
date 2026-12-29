using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Auth;

namespace OnlineBooking.Api.Validation;

/// <summary>
/// Validates that a role value is one of the allowed values, case-insensitively ("owner" is
/// as valid as "Owner"). Null or empty values are treated as valid so that <see cref="RequiredAttribute"/>
/// is the single source of the "field is required" error and optional role fields keep their default.
/// The allowed values can be restricted, for example so that self-registration never creates
/// administrator accounts.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class ValidRoleAttribute : ValidationAttribute
{
    private readonly string[] _allowedRoles;

    /// <summary>Creates the attribute allowing every known platform role.</summary>
    public ValidRoleAttribute()
        : this(Roles.Allowed)
    {
    }

    /// <summary>Creates the attribute allowing only the given roles.</summary>
    public ValidRoleAttribute(params string[] allowedRoles)
    {
        _allowedRoles = allowedRoles;
    }

    public override bool IsValid(object? value)
    {
        if (value is not string text || text.Length == 0)
        {
            return true;
        }

        return _allowedRoles.Any(allowed =>
            string.Equals(allowed, text, StringComparison.OrdinalIgnoreCase));
    }

    public override string FormatErrorMessage(string name) =>
        $"{name} must be one of: {string.Join(", ", _allowedRoles)}.";
}
