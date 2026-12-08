using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Validation;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for creating a special price for a date range of a house.
/// </summary>
public sealed class CreateSpecialPriceRequest
{
    /// <summary>First covered date (inclusive).</summary>
    [Required(ErrorMessage = "Start date is required.")]
    public DateOnly? StartDate { get; set; }

    /// <summary>Last covered date (inclusive); must be on or after the start date.</summary>
    [Required(ErrorMessage = "End date is required.")]
    [DateRange(nameof(StartDate))]
    public DateOnly? EndDate { get; set; }

    /// <summary>Price per night for each covered date.</summary>
    [Required(ErrorMessage = "Price is required.")]
    [PricePrecision]
    [Range(0.01, 1_000_000, ErrorMessage = "Price must be a positive amount between 0.01 and 1,000,000.")]
    public decimal? Price { get; set; }
}

/// <summary>
/// Payload for updating an existing special price; the whole range and price are replaced.
/// </summary>
public sealed class UpdateSpecialPriceRequest
{
    /// <summary>New first covered date (inclusive).</summary>
    [Required(ErrorMessage = "Start date is required.")]
    public DateOnly? StartDate { get; set; }

    /// <summary>New last covered date (inclusive); must be on or after the start date.</summary>
    [Required(ErrorMessage = "End date is required.")]
    [DateRange(nameof(StartDate))]
    public DateOnly? EndDate { get; set; }

    /// <summary>New price per night for each covered date.</summary>
    [Required(ErrorMessage = "Price is required.")]
    [PricePrecision]
    [Range(0.01, 1_000_000, ErrorMessage = "Price must be a positive amount between 0.01 and 1,000,000.")]
    public decimal? Price { get; set; }
}

/// <summary>
/// Public representation of a special price; the currency of the house accompanies the amount.
/// </summary>
public sealed record SpecialPriceResponse(
    int Id,
    int HouseId,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Price,
    string Currency,
    DateTime CreatedAt,
    DateTime UpdatedAt);
