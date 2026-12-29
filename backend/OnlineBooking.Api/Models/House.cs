using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Models;

/// <summary>
/// A house offered for booking by its owner.
/// </summary>
public class House
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>Owner of the house; only the owner may change or delete it.</summary>
    public int OwnerId { get; set; }

    /// <summary>Navigation to the owner account.</summary>
    public AppUser Owner { get; set; } = null!;

    /// <summary>Display name of the house.</summary>
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of the house shown on the detail page.</summary>
    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Where the house is located (free-text address or area).</summary>
    [Required, StringLength(200)]
    public string Location { get; set; } = string.Empty;

    /// <summary>Maximum number of guests the house accommodates.</summary>
    [Range(1, 50)]
    public int Capacity { get; set; }

    /// <summary>Base price per night, applied when no special price covers the date.</summary>
    [Range(0.01, 1_000_000)]
    public decimal BasePrice { get; set; }

    /// <summary>Currency of all prices of the house (3-letter code, e.g. USD or EUR).</summary>
    [Required, StringLength(3, MinimumLength = 3)]
    public string Currency { get; set; } = "USD";

    /// <summary>UTC moment the house was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC moment the house was last updated.</summary>
    public DateTime UpdatedAt { get; set; }
}
