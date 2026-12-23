namespace OnlineBooking.Api.Models;

/// <summary>Why a booking status transition was rejected.</summary>
public enum TransitionFailure
{
    /// <summary>The transition itself does not exist in the booking lifecycle.</summary>
    InvalidTransition,

    /// <summary>The transition exists but the acting user may not perform it.</summary>
    NotAllowedForActor,
}

/// <summary>
/// The result of a booking status transition: success, or the kind of rejection with a
/// human-readable message.
/// </summary>
public sealed record TransitionResult(bool Success, TransitionFailure? Failure = null, string? Message = null)
{
    public static TransitionResult Ok { get; } = new(true);

    public static TransitionResult Invalid(string message) => new(false, TransitionFailure.InvalidTransition, message);

    public static TransitionResult NotAllowed(string message) => new(false, TransitionFailure.NotAllowedForActor, message);
}

/// <summary>
/// The booking lifecycle rules: the allowed status transitions and who may perform them.
/// A booking goes pending → confirmed (by the house owner) or pending/confirmed → cancelled
/// (by the house owner or the booking guest). Every other transition is rejected.
/// </summary>
public static class BookingTransitions
{
    /// <summary>Whether the status transition exists in the booking lifecycle at all.</summary>
    public static bool IsAllowed(string currentStatus, string targetStatus) =>
        (currentStatus, targetStatus) switch
        {
            (BookingStatus.Pending, BookingStatus.Confirmed) => true,
            (BookingStatus.Pending, BookingStatus.Cancelled) => true,
            (BookingStatus.Confirmed, BookingStatus.Cancelled) => true,
            _ => false,
        };

    /// <summary>
    /// Whether the status transition may be performed by the acting user: only the owner of
    /// the booked house confirms; the owner or the booking guest cancels.
    /// </summary>
    public static bool IsAllowedFor(string currentStatus, string targetStatus, bool byHouseOwner, bool byBookingGuest) =>
        (currentStatus, targetStatus) switch
        {
            (BookingStatus.Pending, BookingStatus.Confirmed) => byHouseOwner,
            (BookingStatus.Pending, BookingStatus.Cancelled) => byHouseOwner || byBookingGuest,
            (BookingStatus.Confirmed, BookingStatus.Cancelled) => byHouseOwner || byBookingGuest,
            _ => false,
        };
}
