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
}
