using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// The result of applying a promo code to a booking total: the base total, the discount
/// amount and the final total, reported separately.
/// </summary>
public sealed record PromoDiscount(
    decimal BaseTotal,
    decimal DiscountAmount,
    decimal FinalTotal);

/// <summary>
/// Calculates the discount a promo code grants on top of the accommodation total. A fixed
/// code subtracts its amount, a percentage code subtracts its share of the total; the
/// discount never exceeds the total, so the final amount is never negative.
/// </summary>
public interface IPromoDiscountCalculator
{
    /// <summary>Applies the promo code discount to the given base total.</summary>
    PromoDiscount Apply(decimal baseTotal, PromoCode promoCode);
}
