using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// The effective price for one date: the amount to charge and whether it comes from a
/// special price entry.
/// </summary>
public sealed record EffectivePrice(decimal Price, bool IsSpecial);

/// <summary>
/// Applies the pricing rules of the platform consistently wherever a price for a date is
/// displayed or calculated: the special price of the date overrides the base price, without
/// modifying the stored base price.
/// </summary>
public interface IPricingService
{
    /// <summary>
    /// Returns the effective price for the given date of the house: the covering special
    /// price when one exists, the base price otherwise.
    /// </summary>
    /// <exception cref="InvalidOperationException">The house has no usable base price.</exception>
    EffectivePrice GetEffectivePrice(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly date);
}
