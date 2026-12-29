using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Validation;

/// <summary>
/// Validates that a price is a positive amount with at most two decimal places
/// (e.g. 99.99 is valid, 99.999 or 0/-5 are not).
/// Null values are treated as valid so that <see cref="RequiredAttribute"/> is the single
/// source of the "field is required" error.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class PricePrecisionAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return true;
        }

        if (value is not decimal price)
        {
            return false;
        }

        if (price <= 0)
        {
            return false;
        }

        return decimal.Round(price, 2, MidpointRounding.AwayFromZero) == price;
    }

    public override string FormatErrorMessage(string name) =>
        $"{name} must be a positive amount with at most two decimal places.";
}
