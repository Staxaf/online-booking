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

    /// <inheritdoc />
    public IReadOnlyList<DailyPrice> GetDailyPrices(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly from, DateOnly to)
    {
        ValidateRange(from, to);

        var prices = new List<DailyPrice>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var effective = GetEffectivePrice(house, specialPrices, date);
            prices.Add(new DailyPrice(date, effective.Price, effective.IsSpecial));
        }

        return prices;
    }

    /// <inheritdoc />
    public IReadOnlyList<NightPrice> GetNightlyBreakdown(House house, IReadOnlyList<SpecialPrice> specialPrices, DateOnly checkIn, DateOnly checkOut)
    {
        if (checkIn >= checkOut)
        {
            throw new ArgumentException("Check-out must be after check-in; a stay covers at least one night.");
        }

        ValidateRange(checkIn, checkOut.AddDays(-1));

        var nights = new List<NightPrice>();
        var runningTotal = 0m;
        for (var night = checkIn; night < checkOut; night = night.AddDays(1))
        {
            var effective = GetEffectivePrice(house, specialPrices, night);
            runningTotal += effective.Price;
            nights.Add(new NightPrice(night, effective.Price, effective.IsSpecial, runningTotal));
        }

        return nights;
    }

    private static void ValidateRange(DateOnly from, DateOnly to)
    {
        if (from > to)
        {
            throw new ArgumentException("The start of the range must not be after its end.");
        }

        if (to.DayNumber - from.DayNumber + 1 > IPricingService.MaxDaysPerRange)
        {
            throw new ArgumentException(
                $"The requested range is too long; at most {IPricingService.MaxDaysPerRange} dates can be calculated at once.");
        }
    }
}
