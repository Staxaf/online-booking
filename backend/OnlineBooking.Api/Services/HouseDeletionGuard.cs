using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Placeholder implementation of <see cref="IHouseDeletionGuard"/> for Sprint 1: bookings are
/// introduced by the Sprint 2 booking tasks, so no house can have active bookings yet and the
/// guard always allows deletion. When the booking model lands, this is the single place to
/// wire the real check (pending or confirmed bookings of the house).
/// </summary>
public sealed class HouseDeletionGuard : IHouseDeletionGuard
{
    private readonly AppDbContext _db;

    public HouseDeletionGuard(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public Task<bool> HasActiveBookingsAsync(int houseId)
    {
        // Sprint 2: return await _db.Bookings.AnyAsync(b => b.HouseId == houseId &&
        //     (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed));
        return Task.FromResult(false);
    }
}
