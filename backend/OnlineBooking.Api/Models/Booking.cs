using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Models;

/// <summary>
/// A booking of a house by a user for a stay period. A booking covers the nights from
/// <see cref="CheckIn"/> (inclusive) to <see cref="CheckOut"/> (exclusive) — the check-out
/// day itself is not a night of the stay.
/// </summary>
public class Booking
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>Booked house.</summary>
    public int HouseId { get; set; }

    /// <summary>Navigation to the booked house.</summary>
    public House House { get; set; } = null!;

    /// <summary>The user (guest) who created the booking.</summary>
    public int UserId { get; set; }

    /// <summary>Navigation to the user who created the booking.</summary>
    public AppUser User { get; set; } = null!;

    /// <summary>First night of the stay; arrival day.</summary>
    public DateOnly CheckIn { get; set; }

    /// <summary>Day after the last night of the stay; departure day.</summary>
    public DateOnly CheckOut { get; set; }

    /// <summary>Lifecycle status: pending, confirmed or cancelled (see <see cref="BookingStatus"/>).</summary>
    [Required]
    [StringLength(20)]
    public string Status { get; set; } = BookingStatus.Pending;

    /// <summary>UTC moment the booking was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC moment the booking was last changed (status or details).</summary>
    public DateTime UpdatedAt { get; set; }
}
