using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// Sums the effective nightly prices of a stay into its total cost. The calculation is the
/// single place that produces the final amount of a stay, so the booking creation flow
/// (Sprint 2) reuses it to store the booking amount.
/// </summary>
public sealed class CostCalculator : ICostCalculator
{
    private readonly IPricingService _pricing;

    public CostCalculator(IPricingService pricing)
    {
        _pricing = pricing;
    }

    /// <inheritdoc />
    public StayCost Calculate(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly checkIn, DateOnly checkOut)
    {
        var nights = _pricing.GetNightlyBreakdown(house, specialPrices, checkIn, checkOut);

        var breakdown = nights
            .Select(night => new CostBreakdownEntry(night.Date, night.Price, night.IsSpecial))
            .ToList();

        var total = nights[^1].RunningTotal;

        // The base (pre-discount) total: identical to the total until promo codes are
        // introduced in Sprint 3; discounts will be computed on top of this value.
        var baseTotal = total;

        return new StayCost(
            checkIn,
            checkOut,
            nights.Count,
            breakdown,
            total,
            baseTotal,
            house.Currency);
    }
}
