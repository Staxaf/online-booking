using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Validation;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for creating a new house. Validated consistently by the API.
/// </summary>
public sealed class CreateHouseRequest
{
    /// <summary>Display name of the house.</summary>
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of the house.</summary>
    [Required(ErrorMessage = "Description is required.")]
    [StringLength(2000, ErrorMessage = "Description must not exceed 2000 characters.")]
    public string Description { get; set; } = string.Empty;

    /// <summary>Free-text location of the house.</summary>
    [Required(ErrorMessage = "Location is required.")]
    [StringLength(200, ErrorMessage = "Location must not exceed 200 characters.")]
    public string Location { get; set; } = string.Empty;

    /// <summary>Maximum number of guests.</summary>
    [Required(ErrorMessage = "Capacity is required.")]
    [Range(1, 50, ErrorMessage = "Capacity must be between 1 and 50 guests.")]
    public int Capacity { get; set; }

    /// <summary>Base price per night; must be a positive amount with at most two decimals.</summary>
    [Required(ErrorMessage = "Base price is required.")]
    [PricePrecision]
    [Range(0.01, 1_000_000, ErrorMessage = "Base price must be a positive amount between 0.01 and 1,000,000.")]
    public decimal BasePrice { get; set; }

    /// <summary>Currency of the house prices (3-letter code, e.g. USD or EUR). Defaults to USD.</summary>
    [StringLength(3, MinimumLength = 3, ErrorMessage = "Currency must be a 3-letter code.")]
    public string? Currency { get; set; }
}
