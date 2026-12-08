namespace OnlineBooking.Api.Services;

/// <summary>
/// Guards house deletion: houses with active (pending or confirmed) bookings may not be
/// deleted.
/// </summary>
public interface IHouseDeletionGuard
{
    /// <summary>
    /// Returns true when the house has active bookings and must not be deleted.
    /// </summary>
    Task<bool> HasActiveBookingsAsync(int houseId);
}
