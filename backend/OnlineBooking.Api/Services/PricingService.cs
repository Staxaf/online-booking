using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>
/// The single source of the platform pricing rules.
/// <para>
/// Special prices are applied whenever an effective price for a date is computed, and they
/// override the base price on every date of their validity period (StartDate and EndDate
/// included) without changing the stored base price.
/// </para>
/// <para>
/// Overlapping special price entries are prevented by the API, but the resolver is still
/// deterministic: when several entries cover a date, the most recently created entry wins
/// (ties are resolved by the higher identifier).
/// </para>
/// </summary>
public sealed class PricingService : IPricingService
{
    /// <inheritdoc />
    public EffectivePrice GetEffectivePrice(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly date)
    {
        if (house.BasePrice <= 0)
        {
            throw new InvalidOperationException(
                $"House {house.Id} has no base price set; its prices cannot be calculated.");
        }

        // The special price of the date: entries covering the date, newest first.
        var covering = specialPrices
            .Where(entry => entry.HouseId == house.Id && entry.StartDate <= date && date <= entry.EndDate)
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry.Id)
            .FirstOrDefault();

        if (covering is not null)
        {
            return new EffectivePrice(covering.Price, IsSpecial: true);
        }

        return new EffectivePrice(house.BasePrice, IsSpecial: false);
    }
}
