using Microsoft.EntityFrameworkCore;
using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Default implementation of <see cref="IPromoCodeValidator"/>. Usage is counted from
/// the usage records reserved by bookings: an unreleased record holds one usage of the
/// code; a cancellation releases the reservation (see the usage release flow).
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

        // Usage counting: every unreleased usage record holds one usage of the code; a
        // cancelled booking releases its reservation.
        var totalUsage = await _db.PromoCodeUsages.CountAsync(
            usage => usage.PromoCodeId == promoCode.Id && usage.ReleasedAt == null,
            cancellationToken);
        if (totalUsage >= promoCode.MaxUsageCount)
        {
            return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.TotalLimitReached);
        }

        if (userId is int user && promoCode.MaxUsagePerUser is int perUserLimit)
        {
            var userUsage = await _db.PromoCodeUsages.CountAsync(
                usage => usage.PromoCodeId == promoCode.Id
                    && usage.ReleasedAt == null
                    && usage.UserId == user,
                cancellationToken);
            if (userUsage >= perUserLimit)
            {
                return PromoCodeValidationResult.Failed(PromoCodeValidationFailure.UserLimitReached);
            }
        }

        return PromoCodeValidationResult.Valid(promoCode);
    }
}
