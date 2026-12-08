using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Auth;

namespace OnlineBooking.Api.Validation;

/// <summary>
/// Validates that a role value is a known platform role, case-insensitively ("owner" is as
/// valid as "Owner"). Null or empty values are treated as valid so that <see cref="RequiredAttribute"/>
/// is the single source of the "field is required" error and optional role fields keep their default.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class ValidRoleAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not string text || text.Length == 0)
        {
            return true;
        }

        return Roles.IsValid(text);
    }

    public override string FormatErrorMessage(string name) =>
        $"{name} must be one of: {string.Join(", ", Roles.Allowed)}.";
}
