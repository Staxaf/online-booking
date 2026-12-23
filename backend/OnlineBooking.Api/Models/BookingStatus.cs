namespace OnlineBooking.Api.Models;

/// <summary>
/// Status values of a booking. Stored as a string in the database; the database itself
/// only accepts these values through a check constraint.
/// </summary>
public static class BookingStatus
{
    /// <summary>Initial status of every new booking: waiting for the owner's decision.</summary>
    public const string Pending = "Pending";

    /// <summary>The owner confirmed the request; the covered dates are blocked.</summary>
    public const string Confirmed = "Confirmed";

    /// <summary>The booking was cancelled by the owner or the guest; its dates are free again.</summary>
    public const string Cancelled = "Cancelled";

    /// <summary>All statuses a booking can have.</summary>
    public static readonly IReadOnlyList<string> All = [Pending, Confirmed, Cancelled];

    /// <summary>Statuses that occupy the dates of a booking (pending or confirmed).</summary>
    public static readonly IReadOnlyList<string> Active = [Pending, Confirmed];
}
