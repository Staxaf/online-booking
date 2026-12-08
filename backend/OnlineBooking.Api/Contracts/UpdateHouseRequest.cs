using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Validation;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for updating a house. Only provided fields are updated; omitted fields keep
/// their current values.
/// </summary>
public sealed class UpdateHouseRequest
{
    /// <summary>New display name, or null to keep the current one.</summary>
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string? Name { get; set; }

    /// <summary>New description, or null to keep the current one.</summary>
    [StringLength(2000, ErrorMessage = "Description must not exceed 2000 characters.")]
    public string? Description { get; set; }

    /// <summary>New location, or null to keep the current one.</summary>
    [StringLength(200, ErrorMessage = "Location must not exceed 200 characters.")]
    public string? Location { get; set; }

    /// <summary>New capacity, or null to keep the current one.</summary>
    [Range(1, 50, ErrorMessage = "Capacity must be between 1 and 50 guests.")]
    public int? Capacity { get; set; }

    /// <summary>New base price per night, or null to keep the current one.</summary>
    [PricePrecision]
    [Range(0.01, 1_000_000, ErrorMessage = "Base price must be a positive amount between 0.01 and 1,000,000.")]
    public decimal? BasePrice { get; set; }

    /// <summary>New currency (3-letter code), or null to keep the current one.</summary>
    [StringLength(3, MinimumLength = 3, ErrorMessage = "Currency must be a 3-letter code.")]
    public string? Currency { get; set; }
}
