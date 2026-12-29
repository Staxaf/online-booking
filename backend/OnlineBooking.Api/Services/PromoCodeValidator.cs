using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Default implementation of <see cref="IPromoCodeValidator"/>. Usage is currently counted
/// from the active bookings that carry the code: a cancelled booking releases its usage.
/// </summary>
public sealed class PromoCodeValidator : IPromoCodeValidator
{
    private readonly AppDbContext _db;

    public PromoCodeValidator(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<PromoCodeValidationResult> ValidateAsync(
        string code,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        // Codes are stored upper-cased, so the lookup is effectively case-insensitive.
        var normalized = code.Trim().ToUpperInvariant();

        var promoCode = await _db.PromoCodes
            .FirstOrDefaultAsync(promo => promo.Code == normalized, cancellationToken);
        if (promoCode is null)
        {
            return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.NotFound);
        }

        if (!promoCode.IsActive)
        {
            return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.Inactive);
        }

        // Both ends of the validity period are inclusive.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (today < promoCode.ValidFrom)
        {
            return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.NotStarted);
        }

        if (today > promoCode.ValidTo)
        {
            return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.Expired);
        }

        // Usage counting: every active booking with this code holds one usage; cancelled
        // bookings release theirs.
        var totalUsage = await _db.Bookings.CountAsync(
            booking => booking.PromoCode == promoCode.Code && booking.Status != BookingStatus.Cancelled,
            cancellationToken);
        if (totalUsage >= promoCode.MaxUsageCount)
        {
            return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.TotalLimitReached);
        }

        if (userId is int user && promoCode.MaxUsagePerUser is int perUserLimit)
        {
            var userUsage = await _db.Bookings.CountAsync(
                booking => booking.PromoCode == promoCode.Code
                    && booking.Status != BookingStatus.Cancelled
                    && booking.UserId == user,
                cancellationToken);
            if (userUsage >= perUserLimit)
            {
                return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.UserLimitReached);
            }
        }

        return PromoCodeValidationResult.Valid(promoCode);
    }
}
