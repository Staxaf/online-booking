using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Implementation of <see cref="IHouseDeletionGuard"/> backed by the bookings table: a house
/// with pending or confirmed bookings cannot be deleted. Cancelled bookings do not block the
/// deletion (their dates are free again).
/// </summary>
public sealed class HouseDeletionGuard : IHouseDeletionGuard
{
    private readonly AppDbContext _db;

    public HouseDeletionGuard(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public Task<bool> HasActiveBookingsAsync(int houseId) =>
        _db.Bookings.AnyAsync(booking => booking.HouseId == houseId
            && BookingStatus.Active.Contains(booking.Status));
}
