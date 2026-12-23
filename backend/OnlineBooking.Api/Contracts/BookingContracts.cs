using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Models;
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

    /// <summary>
    /// Number of guests of the stay (1 to 50). Optional: the business rule defaults the
    /// booking to a single guest when the value is omitted.
    /// </summary>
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
/// Query parameters of the owner's bookings endpoint: the shared booking sorting plus
/// optional filters by booking status and house.
/// </summary>
public sealed class OwnerBookingsQuery : BookingsQuery
{
    /// <summary>Optional booking status filter: <c>Pending</c>, <c>Confirmed</c> or <c>Cancelled</c>.</summary>
    public string? Status { get; set; }

    /// <summary>Optional house filter; bookings of houses the owner does not own never match.</summary>
    public int? HouseId { get; set; }

    /// <summary>Returns the normalized status filter (null when no filter is given), or "" when the value is unknown.</summary>
    public string? NormalizeStatus()
    {
        if (string.IsNullOrWhiteSpace(Status))
        {
            return null;
        }

        return BookingStatus.All.FirstOrDefault(known =>
            string.Equals(known, Status.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "";
    }
}

/// <summary>
/// Error returned when the number of guests exceeds the capacity of the house. In addition
/// to the field error, <paramref name="MaxGuests"/> carries the limit in machine-readable
/// form, so clients can clamp their guest selectors without parsing the message.
/// </summary>
public sealed record GuestCapacityErrorResponse(
    string Message,
    IDictionary<string, string[]>? Errors,
    int MaxGuests) : ErrorResponse(Message, Errors);

/// <summary>
/// Public representation of a booking: the house, the guest, the stay period, the number
/// of guests, the price breakdown, the lifecycle status and, when the booking was
/// cancelled, when and by whom.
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
    DateTime UpdatedAt,
    DateTime? CancelledAt,
    string? CancelledBy);

/// <summary>
/// Query parameters of the booking list endpoints: pagination plus sorting by creation date
/// or check-in date. Unknown sorting values are rejected.
/// </summary>
public class BookingsQuery : PaginationQuery
{
    /// <summary>Field to sort by: <c>createdAt</c> (default) or <c>checkIn</c>.</summary>
    public string? SortBy { get; set; }

    /// <summary>Sort direction: <c>desc</c> (default) or <c>asc</c>.</summary>
    public string? SortDir { get; set; }

    /// <summary>Returns the normalized (sortBy, sortDir) pair, or null when the values are unknown.</summary>
    public (string SortBy, string SortDir)? NormalizeSorting()
    {
        var sortBy = string.IsNullOrWhiteSpace(SortBy) ? "createdAt" : SortBy.Trim();
        var sortDir = string.IsNullOrWhiteSpace(SortDir) ? "desc" : SortDir.Trim();

        var sortByKnown =
            string.Equals(sortBy, "createdAt", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sortBy, "checkIn", StringComparison.OrdinalIgnoreCase);
        var sortDirKnown =
            string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);

        if (!sortByKnown || !sortDirKnown)
        {
            return null;
        }

        return (sortBy.ToLowerInvariant(), sortDir.ToLowerInvariant());
    }
}
