using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// The effective price for one calendar date of a range, as returned by the daily prices
/// calculation.
/// </summary>
public sealed record DailyPrice(DateOnly Date, decimal Price, bool IsSpecial);

/// <summary>
/// The effective price for one date: the amount to charge and whether it comes from a
/// special price entry.
/// </summary>
public sealed record EffectivePrice(decimal Price, bool IsSpecial);

/// <summary>
/// One night of a stay in the per-night breakdown: the night's date, its effective price,
/// whether a special price applies, and the running total of the stay after this night.
/// </summary>
public sealed record NightPrice(DateOnly Date, decimal Price, bool IsSpecial, decimal RunningTotal);

/// <summary>
/// Applies the pricing rules of the platform consistently wherever a price for a date is
/// displayed or calculated: the special price of the date overrides the base price, without
/// modifying the stored base price.
/// </summary>
public interface IPricingService
{
    /// <summary>Maximum number of dates returned by range calculations.</summary>
    public const int MaxDaysPerRange = 366;

    /// <summary>
    /// Returns the effective price for the given date of the house: the covering special
    /// price when one exists, the base price otherwise.
    /// </summary>
    /// <exception cref="InvalidOperationException">The house has no usable base price.</exception>
    EffectivePrice GetEffectivePrice(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly date);

    /// <summary>
    /// Returns the effective price for every date of the given range (both ends included).
    /// </summary>
    /// <exception cref="ArgumentException">The range is invalid or too long.</exception>
    IReadOnlyList<DailyPrice> GetDailyPrices(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly from, DateOnly to);

    /// <summary>
    /// Returns the per-night breakdown of a stay: the effective price of every night between
    /// check-in and check-out (check-out itself is not a night), with running totals.
    /// </summary>
    /// <exception cref="ArgumentException">The stay is invalid or too long.</exception>
    IReadOnlyList<NightPrice> GetNightlyBreakdown(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly checkIn, DateOnly checkOut);
}
