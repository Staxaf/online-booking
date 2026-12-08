using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Validation;

/// <summary>
/// Validates that a string value is one of the allowed values (case-insensitive).
/// Null or empty values are treated as valid so that <see cref="RequiredAttribute"/>
/// is the single source of the "field is required" error.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class AllowedValuesAttribute : ValidationAttribute
{
    private readonly string[] _allowed;

    public AllowedValuesAttribute(params string[] allowed)
    {
        _allowed = allowed;
    }

    public override bool IsValid(object? value)
    {
        if (value is not string text || text.Length == 0)
        {
            return true;
        }

        return _allowed.Contains(text, StringComparer.OrdinalIgnoreCase);
    }

    public override string FormatErrorMessage(string name) =>
        $"{name} must be one of: {string.Join(", ", _allowed)}.";
}
