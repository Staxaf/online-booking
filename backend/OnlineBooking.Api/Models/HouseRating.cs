using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Models;

/// <summary>
/// A numerical rating of a house left by a guest after a completed stay. Each booking can
/// carry at most one rating, which keeps ratings tied to real visits.
/// </summary>
public class HouseRating
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>The rated house.</summary>
    public int HouseId { get; set; }

    /// <summary>Navigation to the rated house.</summary>
    public House House { get; set; } = null!;

    /// <summary>The guest who submitted the rating.</summary>
    public int UserId { get; set; }

    /// <summary>Navigation to the guest who submitted the rating.</summary>
    public AppUser User { get; set; } = null!;

    /// <summary>The completed stay the rating belongs to; unique per booking.</summary>
    public int BookingId { get; set; }

    /// <summary>Navigation to the completed stay.</summary>
    public Booking Booking { get; set; } = null!;

    /// <summary>The rating value, from 1 (worst) to 5 (best).</summary>
    [Range(1, 5)]
    public int Value { get; set; }

    /// <summary>UTC moment the rating was submitted.</summary>
    public DateTime CreatedAt { get; set; }
}
