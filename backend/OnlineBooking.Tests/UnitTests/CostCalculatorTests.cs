using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for the accommodation cost calculation (KAN-40).
/// </summary>
public class CostCalculatorTests
{
    private readonly CostCalculator _calculator = new(new PricingService());

    private static House House(decimal basePrice, string currency = "USD") => new()
    {
        Id = 1,
        Name = "House",
        Description = "d",
        Location = "l",
        Capacity = 2,
        BasePrice = basePrice,
        Currency = currency,
    };

    private static SpecialPrice Special(DateOnly start, DateOnly end, decimal price) => new()
    {
        Id = 1,
        HouseId = 1,
        StartDate = start,
        EndDate = end,
        Price = price,
        CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
    };

    [Fact]
    public void Calculate_WithBasePricesOnly_Sums_All_Nights()
    {
        var house = House(100m);

        var cost = _calculator.Calculate(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 28));

        Assert.Equal(4, cost.NightsCount);
        Assert.Equal(400m, cost.Total);
        Assert.Equal(4, cost.Breakdown.Count);
        Assert.Equal("USD", cost.Currency);
    }

    [Fact]
    public void Calculate_SingleNightStay()
    {
        var house = House(85m);

        var cost = _calculator.Calculate(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25));

        Assert.Equal(1, cost.NightsCount);
        Assert.Equal(85m, cost.Total);
        Assert.Single(cost.Breakdown);
    }

    [Fact]
    public void Calculate_IncludesSpecialPricesCorrectly()
    {
        var house = House(100m);
        var special = Special(new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26), 150m);

        var cost = _calculator.Calculate(house, new[] { special },
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 28));

        // 100 + 150 + 150 + 100
        Assert.Equal(500m, cost.Total);

        var breakdownPrices = cost.Breakdown.Select(entry => entry.Price).ToList();
        Assert.Equal(new[] { 100m, 150m, 150m, 100m }, breakdownPrices);
    }

    [Fact]
    public void Calculate_ReturnsPerNightBreakdown()
    {
        var house = House(100m);

        var cost = _calculator.Calculate(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 27));

        Assert.Equal(3, cost.Breakdown.Count);
        Assert.Equal(new DateOnly(2026, 12, 24), cost.Breakdown[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 25), cost.Breakdown[1].Date);
        Assert.Equal(new DateOnly(2026, 12, 26), cost.Breakdown[2].Date);
    }

    [Fact]
    public void Calculate_ExposeBaseTotal_ForPromoDiscounts()
    {
        var house = House(100m);

        var cost = _calculator.Calculate(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26));

        // Promo code discounts (Sprint 3) will be computed on top of BaseTotal.
        Assert.Equal(200m, cost.BaseTotal);
        Assert.Equal(cost.Total, cost.BaseTotal);
    }

    [Fact]
    public void Calculate_WithCurrency_ReturnsCurrencyWithTotal()
    {
        var house = House(100m, currency: "EUR");

        var cost = _calculator.Calculate(house, Array.Empty<SpecialPrice>(),
            new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26));

        Assert.Equal("EUR", cost.Currency);
    }

    [Fact]
    public void Calculate_InvalidPeriod_IsRejected()
    {
        var house = House(100m);

        Assert.Throws<ArgumentException>(() => _calculator.Calculate(
            house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 26)));
    }

    [Fact]
    public void Calculate_HouseWithoutBasePrice_IsRejected()
    {
        var house = House(0m);

        Assert.Throws<InvalidOperationException>(() => _calculator.Calculate(
            house, Array.Empty<SpecialPrice>(), new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26)));
    }
}
