using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Validation;

/// <summary>
/// Validates that a password is strong enough: at least <see cref="MinimumLength"/>
/// characters, at least one letter and at least one digit.
/// Null or empty values are treated as valid so that <see cref="RequiredAttribute"/>
/// is the single source of the "field is required" error.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class PasswordStrengthAttribute : ValidationAttribute
{
    public const int MinimumLength = 8;

    public override bool IsValid(object? value)
    {
        if (value is not string password || password.Length == 0)
        {
            return true;
        }

        if (password.Length < MinimumLength)
        {
            return false;
        }

        if (!password.Any(char.IsLetter))
        {
            return false;
        }

        if (!password.Any(char.IsDigit))
        {
            return false;
        }

        return true;
    }

    public override string FormatErrorMessage(string name) =>
        $"{name} must be at least {MinimumLength} characters long and contain at least one letter and one digit.";
}
