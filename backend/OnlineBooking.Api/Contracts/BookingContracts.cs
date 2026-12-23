using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Validation;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for creating a booking of a house for the authenticated user.
/// </summary>
public sealed class CreateBookingRequest
{
    /// <summary>Id of the house to book.</summary>
    [Required(ErrorMessage = "House id is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "House id must be a positive number.")]
    public int? HouseId { get; set; }

    /// <summary>Check-in date (arrival day), format YYYY-MM-DD.</summary>
    [Required(ErrorMessage = "Check-in date is required.")]
    public DateOnly? CheckIn { get; set; }

    /// <summary>Check-out date (departure day), format YYYY-MM-DD; must be after check-in.</summary>
    [Required(ErrorMessage = "Check-out date is required.")]
    public DateOnly? CheckOut { get; set; }

    /// <summary>Number of guests of the stay (1 to 50).</summary>
    [Required(ErrorMessage = "The number of guests is required.")]
    [Range(1, 50, ErrorMessage = "The number of guests must be between 1 and 50.")]
    public int? Guests { get; set; }

    /// <summary>Optional promo code applied to the booking.</summary>
    [StringLength(50)]
    public string? PromoCode { get; set; }
}

/// <summary>Public information about the booked house in booking responses.</summary>
public sealed record BookingHouseInfo(
    int Id,
    string Name,
    string Location,
    int Capacity,
    decimal BasePrice,
    string Currency,
    string? PrimaryImageUrl);

/// <summary>Public information about the guest who created the booking.</summary>
public sealed record BookingGuestInfo(int Id, string Name);

/// <summary>
/// Public representation of a booking: the house, the guest, the stay period, the number of
/// guests, the price breakdown and the lifecycle status.
/// </summary>
public sealed record BookingResponse(
    int Id,
    BookingHouseInfo House,
    BookingGuestInfo Guest,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests,
    string Status,
    decimal BaseTotalPrice,
    decimal DiscountAmount,
    decimal TotalPrice,
    string Currency,
    string? PromoCode,
    DateTime CreatedAt,
    DateTime UpdatedAt);
