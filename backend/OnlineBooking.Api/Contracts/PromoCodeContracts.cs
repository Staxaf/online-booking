using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for creating a promo code. Field-level rules live on the attributes; the
/// cross-field rules (discount value within the range of its type, ordered validity
/// period, positive limits) are checked by <see cref="Validate"/>.
/// </summary>
public sealed class CreatePromoCodeRequest : IValidatableObject
{
    /// <summary>The code string guests enter; stored upper-cased.</summary>
    [Required(ErrorMessage = "Code is required.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "The code must be between 3 and 50 characters.")]
    public string? Code { get; set; }

    /// <summary>Discount type: "Fixed" or "Percentage" (case-insensitive).</summary>
    [Required(ErrorMessage = "Discount type is required.")]
    public string? DiscountType { get; set; }

    /// <summary>Fixed amount (in the booking currency) or percentage (1..100).</summary>
    [Required(ErrorMessage = "Discount value is required.")]
    [Range(0.01, 1_000_000, ErrorMessage = "The discount value must be a positive amount.")]
    public decimal? DiscountValue { get; set; }

    /// <summary>First day the code can be used (inclusive).</summary>
    [Required(ErrorMessage = "Valid from date is required.")]
    public DateOnly? ValidFrom { get; set; }

    /// <summary>Last day the code can be used (inclusive).</summary>
    [Required(ErrorMessage = "Valid to date is required.")]
    public DateOnly? ValidTo { get; set; }

    /// <summary>How many times the code can be used in total.</summary>
    [Required(ErrorMessage = "Maximum usage count is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "The maximum usage count must be a positive whole number.")]
    public int? MaxUsageCount { get; set; }

    /// <summary>How many times one user may use the code; optional (unlimited when omitted).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "The per-user usage limit must be a positive whole number.")]
    public int? MaxUsagePerUser { get; set; }

    /// <summary>Whether the code can be used once created.</summary>
    public bool? IsActive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // The type must be one of the known discount types.
        var type = PromoDiscountType.Normalize(DiscountType);
        if (type is null && !string.IsNullOrWhiteSpace(DiscountType))
        {
            yield return new ValidationResult(
                $"Discount type must be one of: {string.Join(", ", PromoDiscountType.All)}.",
                [nameof(DiscountType)]);
        }

        // A percentage is at most 100; the upper bound of the shared range attribute
        // covers every fixed amount.
        if (type == PromoDiscountType.Percentage && DiscountValue is > 100)
        {
            yield return new ValidationResult(
                "A percentage discount must not be greater than 100.",
                [nameof(DiscountValue)]);
        }

        // The validity period must be ordered.
        if (ValidFrom is { } from && ValidTo is { } to && from > to)
        {
            yield return new ValidationResult(
                "Valid from must not be after valid to.",
                [nameof(ValidFrom)]);
        }
    }
}

/// <summary>
/// Payload for updating a promo code; the whole definition is replaced.
/// </summary>
public sealed class UpdatePromoCodeRequest : IValidatableObject
{
    /// <summary>The new code string; stored upper-cased.</summary>
    [Required(ErrorMessage = "Code is required.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "The code must be between 3 and 50 characters.")]
    public string? Code { get; set; }

    /// <summary>Discount type: "Fixed" or "Percentage" (case-insensitive).</summary>
    [Required(ErrorMessage = "Discount type is required.")]
    public string? DiscountType { get; set; }

    /// <summary>Fixed amount (in the booking currency) or percentage (1..100).</summary>
    [Required(ErrorMessage = "Discount value is required.")]
    [Range(0.01, 1_000_000, ErrorMessage = "The discount value must be a positive amount.")]
    public decimal? DiscountValue { get; set; }

    /// <summary>First day the code can be used (inclusive).</summary>
    [Required(ErrorMessage = "Valid from date is required.")]
    public DateOnly? ValidFrom { get; set; }

    /// <summary>Last day the code can be used (inclusive).</summary>
    [Required(ErrorMessage = "Valid to date is required.")]
    public DateOnly? ValidTo { get; set; }

    /// <summary>How many times the code can be used in total.</summary>
    [Required(ErrorMessage = "Maximum usage count is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "The maximum usage count must be a positive whole number.")]
    public int? MaxUsageCount { get; set; }

    /// <summary>How many times one user may use the code; optional (unlimited when omitted).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "The per-user usage limit must be a positive whole number.")]
    public int? MaxUsagePerUser { get; set; }

    /// <summary>Whether the code can be used.</summary>
    [Required(ErrorMessage = "Active status is required.")]
    public bool? IsActive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var type = PromoDiscountType.Normalize(DiscountType);
        if (type is null && !string.IsNullOrWhiteSpace(DiscountType))
        {
            yield return new ValidationResult(
                $"Discount type must be one of: {string.Join(", ", PromoDiscountType.All)}.",
                [nameof(DiscountType)]);
        }

        if (type == PromoDiscountType.Percentage && DiscountValue is > 100)
        {
            yield return new ValidationResult(
                "A percentage discount must not be greater than 100.",
                [nameof(DiscountValue)]);
        }

        if (ValidFrom is { } from && ValidTo is { } to && from > to)
        {
            yield return new ValidationResult(
                "Valid from must not be after valid to.",
                [nameof(ValidFrom)]);
        }
    }
}

/// <summary>
/// Public representation of a promo code: the full definition as stored, for the
/// administrators who manage the codes.
/// </summary>
public sealed record PromoCodeResponse(
    int Id,
    string Code,
    string DiscountType,
    decimal DiscountValue,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    int MaxUsageCount,
    int? MaxUsagePerUser,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>Payload for validating a promo code by its code string.</summary>
public sealed class ValidatePromoCodeRequest
{
    /// <summary>The code string as entered by the user.</summary>
    [Required(ErrorMessage = "Code is required.")]
    [StringLength(50, MinimumLength = 1, ErrorMessage = "The code must be between 1 and 50 characters.")]
    public string? Code { get; set; }
}

/// <summary>
/// The discount details of a usable promo code, so the client can preview the discount
/// before the booking is submitted.
/// </summary>
public sealed record PromoCodeValidationResponse(
    string Code,
    string DiscountType,
    decimal DiscountValue);
