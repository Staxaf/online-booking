using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// One night in the per-night breakdown of a stay cost.
/// </summary>
public sealed record CostBreakdownEntry(DateOnly Date, decimal Price, bool IsSpecial);

/// <summary>
/// The calculated cost of a stay: the per-night breakdown, the number of nights, the total
/// amount and the base (pre-discount) total on which promo code discounts will be applied.
/// </summary>
public sealed record StayCost(
    DateOnly CheckIn,
    DateOnly CheckOut,
    int NightsCount,
    IReadOnlyList<CostBreakdownEntry> Breakdown,
    decimal Total,
    decimal BaseTotal,
    string Currency);

/// <summary>
/// Calculates the total accommodation cost of a stay by summing the effective daily prices
/// of all nights between check-in and check-out. The pricing rules are shared with the daily
/// prices API through <see cref="IPricingService"/>.
/// </summary>
public interface ICostCalculator
{
    /// <summary>
    /// Calculates the cost of the stay. The result is also what booking creation will store
    /// as the final amount of the booking (Sprint 2 booking flow).
    /// </summary>
    /// <exception cref="ArgumentException">The stay period is invalid.</exception>
    /// <exception cref="InvalidOperationException">The house has no usable base price.</exception>
    StayCost Calculate(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly checkIn, DateOnly checkOut);
}
