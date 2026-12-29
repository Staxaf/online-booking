using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Default implementation of <see cref="IPromoDiscountCalculator"/>. Monetary values are
/// rounded to two decimal places, half away from zero — the same rule the cost calculator
/// uses for nightly prices.
/// </summary>
public sealed class PromoDiscountCalculator : IPromoDiscountCalculator
{
    /// <inheritdoc />
    public PromoDiscount Apply(decimal baseTotal, PromoCode promoCode)
    {
        decimal discountAmount = promoCode.DiscountType switch
        {
            // A fixed amount is subtracted as-is; percentages above 100 are capped at 100
            // (defensively — the management API rejects them already).
            PromoDiscountType.Fixed => promoCode.DiscountValue,
            PromoDiscountType.Percentage => Math.Round(
                baseTotal * Math.Min(promoCode.DiscountValue, 100m) / 100m,
                2,
                MidpointRounding.AwayFromZero),
            _ => 0m,
        };

        // The discount never takes the total below zero.
        discountAmount = Math.Min(discountAmount, baseTotal);

        return new PromoDiscount(baseTotal, discountAmount, baseTotal - discountAmount);
    }
}
