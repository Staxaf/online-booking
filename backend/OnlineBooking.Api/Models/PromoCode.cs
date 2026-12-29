namespace OnlineBooking.Api.Models;

/// <summary>
/// The type of a promo code discount: a fixed amount subtracted from the booking total or a
/// percentage of it. Stored as a string, exactly like the booking statuses.
/// </summary>
public static class PromoDiscountType
{
    /// <summary>A fixed amount (in the booking currency) subtracted from the total.</summary>
    public const string Fixed = "Fixed";

    /// <summary>A percentage of the total, at most 100.</summary>
    public const string Percentage = "Percentage";

    /// <summary>All discount types a promo code can have.</summary>
    public static readonly IReadOnlyList<string> All = [Fixed, Percentage];

    /// <summary>Checks whether the given value is a known discount type (case-insensitive).</summary>
    public static bool IsValid(string? type) =>
        type is not null && All.Contains(type, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the canonical (exact-case) discount type, or <c>null</c> for unknown values.</summary>
    public static string? Normalize(string? type) =>
        All.FirstOrDefault(known => string.Equals(known, type, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// A promo code: a platform-level marketing instrument that grants a discount on a booking
/// total. Codes are managed by administrators; guests apply them while booking.
/// </summary>
public class PromoCode
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>The code string guests enter, stored upper-cased and trimmed; unique.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Discount type: fixed amount or percentage (see <see cref="PromoDiscountType"/>).</summary>
    public string DiscountType { get; set; } = PromoDiscountType.Fixed;

    /// <summary>The discount value: a positive amount for fixed codes, 1..100 for percentage codes.</summary>
    public decimal DiscountValue { get; set; }

    /// <summary>First day the code can be used (inclusive).</summary>
    public DateOnly ValidFrom { get; set; }

    /// <summary>Last day the code can be used (inclusive).</summary>
    public DateOnly ValidTo { get; set; }

    /// <summary>How many times the code can be used in total.</summary>
    public int MaxUsageCount { get; set; }

    /// <summary>How many times one user may use the code; unlimited when null.</summary>
    public int? MaxUsagePerUser { get; set; }

    /// <summary>Whether the code can be used; deactivated codes are kept for their history.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>UTC moment the code was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC moment the code was last changed.</summary>
    public DateTime UpdatedAt { get; set; }
}
