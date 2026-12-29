using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Models;

/// <summary>
/// A special price for a house that overrides the base price on every date of its range
/// (both StartDate and EndDate included). Ranges of the same house must not overlap, so that
/// exactly one effective price exists per date.
/// </summary>
public class SpecialPrice
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>House the special price belongs to.</summary>
    public int HouseId { get; set; }

    /// <summary>Navigation to the house.</summary>
    public House House { get; set; } = null!;

    /// <summary>First date covered by the special price (inclusive).</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Last date covered by the special price (inclusive).</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Price per night for each covered date.</summary>
    [Range(0.01, 1_000_000)]
    public decimal Price { get; set; }

    /// <summary>UTC moment the special price was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC moment the special price was last updated.</summary>
    public DateTime UpdatedAt { get; set; }
}
