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

    /// <summary>Number of guests of the stay; at most the capacity of the house.</summary>
    [Range(1, 50)]
    public int Guests { get; set; }

    /// <summary>Lifecycle status: pending, confirmed or cancelled (see <see cref="BookingStatus"/>).</summary>
    [Required]
    [StringLength(20)]
    public string Status { get; set; } = BookingStatus.Pending;

    /// <summary>Total cost of the stay at the moment of booking, before any discount.</summary>
    [Range(0.01, 100_000_000)]
    public decimal BaseTotalPrice { get; set; }

    /// <summary>Discount applied through a promo code; zero until promo codes are introduced.</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Final total cost of the stay: the base total minus the discount.</summary>
    [Range(0.01, 100_000_000)]
    public decimal TotalPrice { get; set; }

    /// <summary>Promo code applied to the booking, if any.</summary>
    [StringLength(50)]
    public string? PromoCode { get; set; }

    /// <summary>The promo code record applied to the booking, if any.</summary>
    public int? PromoCodeId { get; set; }

    /// <summary>Navigation to the applied promo code record.</summary>
    public PromoCode? PromoCodeRef { get; set; }

    /// <summary>Currency of the stored amounts (the currency of the house at booking time).</summary>
    [Required]
    [StringLength(3)]
    public string Currency { get; set; } = "USD";

    /// <summary>UTC moment the booking was created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC moment the booking was last changed (status or details).</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>UTC moment the booking was cancelled; null while it is active.</summary>
    public DateTime? CancelledAt { get; set; }

    /// <summary>Who cancelled the booking: <c>Owner</c> or <c>Guest</c>; null while it is active.</summary>
    [StringLength(20)]
    public string? CancelledBy { get; set; }
}
