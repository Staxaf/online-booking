using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for the pricing rules (KAN-67): special prices override the base price on
/// their dates and only there, and the resolution is deterministic.
/// </summary>
public class PricingServiceTests
{
    private readonly PricingService _pricing = new();

    private static House House(decimal basePrice) => new()
    {
        Id = 1,
        Name = "House",
        Description = "d",
        Location = "l",
        Capacity = 2,
        BasePrice = basePrice,
        Currency = "USD",
    };

    private static SpecialPrice Special(DateOnly start, DateOnly end, decimal price, DateTime? createdAt = null, int id = 1) => new()
    {
        Id = id,
        HouseId = 1,
        StartDate = start,
        EndDate = end,
        Price = price,
        CreatedAt = createdAt ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
    };

    [Fact]
    public void Date_Without_Special_Price_Uses_Base_Price()
    {
        var house = House(100m);
        var specials = new[] { Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m) };

        var result = _pricing.GetEffectivePrice(house, specials, new DateOnly(2026, 12, 19));

        Assert.Equal(new EffectivePrice(100m, IsSpecial: false), result);
    }

    [Fact]
    public void Date_With_Special_Price_Uses_The_Special_Price()
    {
        var house = House(100m);
        var specials = new[] { Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m) };

        var result = _pricing.GetEffectivePrice(house, specials, new DateOnly(2026, 12, 22));

        Assert.Equal(new EffectivePrice(150m, IsSpecial: true), result);
    }

    [Theory]
    [InlineData(2026, 12, 20)] // start boundary
    [InlineData(2026, 12, 25)] // end boundary
    public void Boundaries_Of_The_Special_Price_Are_Included(int year, int month, int day)
    {
        var house = House(100m);
        var specials = new[] { Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m) };

        var result = _pricing.GetEffectivePrice(house, specials, new DateOnly(year, month, day));

        Assert.Equal(new EffectivePrice(150m, IsSpecial: true), result);
    }

    [Theory]
    [InlineData(2026, 12, 19)] // day before start
    [InlineData(2026, 12, 26)] // day after end
    public void Dates_Outside_Validity_Period_Use_Base_Price(int year, int month, int day)
    {
        var house = House(100m);
        var specials = new[] { Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m) };

        var result = _pricing.GetEffectivePrice(house, specials, new DateOnly(year, month, day));

        Assert.Equal(new EffectivePrice(100m, IsSpecial: false), result);
    }

    [Fact]
    public void Base_Price_Of_The_House_Is_Never_Modified()
    {
        var house = House(100m);
        var specials = new[] { Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m) };

        _pricing.GetEffectivePrice(house, specials, new DateOnly(2026, 12, 22));

        Assert.Equal(100m, house.BasePrice);
    }

    [Fact]
    public void Overlapping_Entries_Are_Resolved_By_The_Newest_Entry()
    {
        var house = House(100m);
        var older = Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m,
            createdAt: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), id: 1);
        var newer = Special(new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26), 200m,
            createdAt: new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), id: 2);

        var result = _pricing.GetEffectivePrice(house, new[] { older, newer }, new DateOnly(2026, 12, 24));

        Assert.Equal(new EffectivePrice(200m, IsSpecial: true), result);
    }

    [Fact]
    public void Equal_Creation_Moments_Are_Resolved_By_The_Higher_Id()
    {
        var house = House(100m);
        var moment = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        var first = Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m, moment, id: 1);
        var second = Special(new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26), 200m, moment, id: 2);

        var result = _pricing.GetEffectivePrice(house, new[] { first, second }, new DateOnly(2026, 12, 24));

        Assert.Equal(new EffectivePrice(200m, IsSpecial: true), result);
    }

    [Fact]
    public void Special_Prices_Of_Other_Houses_Are_Ignored()
    {
        var house = House(100m);
        var foreignSpecial = Special(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 25), 150m);
        foreignSpecial.HouseId = 42;

        var result = _pricing.GetEffectivePrice(house, new[] { foreignSpecial }, new DateOnly(2026, 12, 22));

        Assert.Equal(new EffectivePrice(100m, IsSpecial: false), result);
    }

    [Fact]
    public void House_Without_Base_Price_Cannot_Be_Priced()
    {
        var house = House(0m);

        Assert.Throws<InvalidOperationException>(
            () => _pricing.GetEffectivePrice(house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 12, 22)));
    }

    // --- Daily accommodation cost calculation (KAN-66) ---

    [Fact]
    public void DailyPrices_Return_Every_Date_Of_The_Range()
    {
        var house = House(100m);

        var prices = _pricing.GetDailyPrices(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 27));

        Assert.Equal(4, prices.Count);
        Assert.Equal(new DateOnly(2026, 12, 24), prices[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 27), prices[3].Date);
        Assert.All(prices, price => Assert.Equal(100m, price.Price));
    }

    [Fact]
    public void DailyPrices_Apply_Special_Prices_On_Covered_Dates_Only()
    {
        var house = House(100m);
        var special = Special(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26), 150m);

        var prices = _pricing.GetDailyPrices(house, new[] { special },
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 27));

        Assert.Equal(100m, prices[0].Price);
        Assert.False(prices[0].IsSpecial);
        Assert.Equal(150m, prices[1].Price);
        Assert.True(prices[1].IsSpecial);
        Assert.Equal(150m, prices[2].Price);
        Assert.True(prices[2].IsSpecial);
        Assert.Equal(100m, prices[3].Price);
        Assert.False(prices[3].IsSpecial);
    }

    [Fact]
    public void NightlyBreakdown_Covers_Every_Night_Between_CheckIn_And_CheckOut()
    {
        var house = House(100m);

        var nights = _pricing.GetNightlyBreakdown(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 27));

        // Three nights: 24th, 25th and 26th; the check-out day itself is not a night.
        Assert.Equal(3, nights.Count);
        Assert.Equal(new DateOnly(2026, 12, 24), nights[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 25), nights[1].Date);
        Assert.Equal(new DateOnly(2026, 12, 26), nights[2].Date);
    }

    [Fact]
    public void NightlyBreakdown_Handles_Single_Night_Stays()
    {
        var house = House(100m);

        var nights = _pricing.GetNightlyBreakdown(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25));

        Assert.Single(nights);
        Assert.Equal(100m, nights[0].Price);
        Assert.Equal(100m, nights[0].RunningTotal);
    }

    [Fact]
    public void NightlyBreakdown_Provides_Running_Totals()
    {
        var house = House(100m);
        var special = Special(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 25), 180m);

        var nights = _pricing.GetNightlyBreakdown(house, new[] { special },
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 27));

        Assert.Equal(100m, nights[0].RunningTotal);         // 100
        Assert.Equal(280m, nights[1].RunningTotal);         // 100 + 180
        Assert.Equal(380m, nights[2].RunningTotal);         // 100 + 180 + 100
    }

    [Fact]
    public void NightlyBreakdown_Matches_The_Daily_Prices_Of_The_Nights()
    {
        var house = House(100m);
        var special = Special(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26), 150m);

        var checkIn = new DateOnly(2026, 12, 24);
        var checkOut = new DateOnly(2026, 12, 28);

        var nights = _pricing.GetNightlyBreakdown(house, new[] { special }, checkIn, checkOut);
        var daily = _pricing.GetDailyPrices(house, new[] { special }, checkIn, checkOut.AddDays(-1));

        Assert.Equal(nights.Count, daily.Count);
        for (var i = 0; i < nights.Count; i++)
        {
            Assert.Equal(daily[i].Date, nights[i].Date);
            Assert.Equal(daily[i].Price, nights[i].Price);
            Assert.Equal(daily[i].IsSpecial, nights[i].IsSpecial);
        }
    }

    [Fact]
    public void NightlyBreakdown_Crossing_Special_Dates_Is_Correct()
    {
        var house = House(100m);
        // 25th and 26th have a special price.
        var special = Special(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26), 150m);

        var nights = _pricing.GetNightlyBreakdown(house, new[] { special },
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 28));

        Assert.Equal(4, nights.Count);
        Assert.Equal(100m, nights[0].Price);
        Assert.Equal(150m, nights[1].Price);
        Assert.Equal(150m, nights[2].Price);
        Assert.Equal(100m, nights[3].Price);
        Assert.Equal(500m, nights[3].RunningTotal);
    }

    [Fact]
    public void NightlyBreakdown_With_CheckOut_Before_Or_At_CheckIn_Is_Rejected()
    {
        var house = House(100m);

        Assert.Throws<ArgumentException>(() => _pricing.GetNightlyBreakdown(
            house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 27)));
        Assert.Throws<ArgumentException>(() => _pricing.GetNightlyBreakdown(
            house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 27)));
    }

    [Fact]
    public void DailyPrices_With_End_Before_Start_Is_Rejected()
    {
        var house = House(100m);

        Assert.Throws<ArgumentException>(() => _pricing.GetDailyPrices(
            house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 26)));
    }

    [Fact]
    public void Ranges_Longer_Than_The_Limit_Are_Rejected()
    {
        var house = House(100m);

        Assert.Throws<ArgumentException>(() => _pricing.GetDailyPrices(
            house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 1, 1), new DateOnly(2028, 1, 1)));
    }
}
