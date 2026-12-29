namespace OnlineBooking.Api.Models;

/// <summary>
/// One reserved usage of a promo code, created together with the booking that applied the
/// code. Unreleased records count against the limits of the code; a cancellation releases
/// the reservation while the record itself is kept for usage statistics.
/// </summary>
public class PromoCodeUsage
{
    /// <summary>Primary key.</summary>
    public int Id { get; set; }

    /// <summary>The used promo code.</summary>
    public int PromoCodeId { get; set; }

    /// <summary>Navigation to the used promo code.</summary>
    public PromoCode PromoCode { get; set; } = null!;

    /// <summary>The booking that reserved the usage; unique per booking.</summary>
    public int BookingId { get; set; }

    /// <summary>Navigation to the booking that reserved the usage.</summary>
    public Booking Booking { get; set; } = null!;

    /// <summary>The user who applied the code.</summary>
    public int UserId { get; set; }

    /// <summary>Navigation to the user who applied the code.</summary>
    public AppUser User { get; set; } = null!;

    /// <summary>UTC moment the usage was reserved (the booking was created).</summary>
    public DateTime ReservedAt { get; set; }

    /// <summary>UTC moment the usage was released (the booking was cancelled); null while reserved.</summary>
    public DateTime? ReleasedAt { get; set; }
}
