using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace OnlineBooking.Api.Validation;

/// <summary>
/// Validates that a date property (e.g. EndDate) is on or after another date property of the
/// same object (e.g. StartDate). Null values are valid so that [Required] reports them.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class DateRangeAttribute : ValidationAttribute
{
    private readonly string _startProperty;

    public DateRangeAttribute(string startProperty)
    {
        _startProperty = startProperty;
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not DateOnly end)
        {
            return ValidationResult.Success;
        }

        var startProperty = validationContext.ObjectInstance.GetType().GetProperty(_startProperty);
        if (startProperty is null)
        {
            return ValidationResult.Success;
        }

        if (startProperty.GetValue(validationContext.ObjectInstance) is not DateOnly start)
        {
            return ValidationResult.Success;
        }

        if (end < start)
        {
            return new ValidationResult(
                "The end date must be on or after the start date.",
                new[] { validationContext.MemberName! });
        }

        return ValidationResult.Success;
    }
}
