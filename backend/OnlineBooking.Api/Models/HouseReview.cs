using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Models;

/// <summary>
/// A written review of a house left by a guest after a completed stay. Each booking can
/// carry at most one review, which keeps reviews tied to real visits.
/// </summary>
public class HouseReview
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>The reviewed house.</summary>
    public int HouseId { get; set; }

    /// <summary>Navigation to the reviewed house.</summary>
    public House House { get; set; } = null!;

    /// <summary>The guest who wrote the review.</summary>
    public int UserId { get; set; }

    /// <summary>Navigation to the guest who wrote the review.</summary>
    public AppUser User { get; set; } = null!;

    /// <summary>The completed stay the review belongs to; unique per booking.</summary>
    public int BookingId { get; set; }

    /// <summary>Navigation to the completed stay.</summary>
    public Booking Booking { get; set; } = null!;

    /// <summary>The review text.</summary>
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Comment { get; set; } = string.Empty;

    /// <summary>UTC moment the review was submitted.</summary>
    public DateTime CreatedAt { get; set; }
}
