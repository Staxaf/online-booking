using OnlineBooking.Api.Models;
using OnlineBooking.Api.Services;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for the promo code discount calculation (KAN-97).
/// </summary>
public class PromoDiscountCalculatorTests
{
    private readonly PromoDiscountCalculator _calculator = new();

    private static PromoCode Promo(string discountType, decimal discountValue) =>
        new()
        {
            Code = "TESTCODE",
            DiscountType = discountType,
            DiscountValue = discountValue,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = new DateOnly(2030, 12, 31),
            MaxUsageCount = 10,
        };

    [Fact]
    public void FixedDiscount_ReducesTheTotalByTheAmount()
    {
        var result = _calculator.Apply(100m, Promo(PromoDiscountType.Fixed, 20m));

        Assert.Equal(100m, result.BaseTotal);
        Assert.Equal(20m, result.DiscountAmount);
        Assert.Equal(80m, result.FinalTotal);
    }

    [Fact]
    public void FixedDiscount_LargerThanTheTotal_CapsTheFinalAtZero()
    {
        var result = _calculator.Apply(30m, Promo(PromoDiscountType.Fixed, 50m));

        Assert.Equal(30m, result.DiscountAmount);
        Assert.Equal(0m, result.FinalTotal);
    }

    [Fact]
    public void PercentageDiscount_ReducesTheTotalProportionally()
    {
        var result = _calculator.Apply(200m, Promo(PromoDiscountType.Percentage, 10m));

        Assert.Equal(20m, result.DiscountAmount);
        Assert.Equal(180m, result.FinalTotal);
    }

    [Fact]
    public void PercentageDiscount_OfOneHundred_ReduceTheTotalToZero()
    {
        var result = _calculator.Apply(250m, Promo(PromoDiscountType.Percentage, 100m));

        Assert.Equal(250m, result.DiscountAmount);
        Assert.Equal(0m, result.FinalTotal);
    }

    [Fact]
    public void PercentageDiscount_IsCappedAtOneHundredPercent()
    {
        // Defensive: values above 100 cannot be stored through the API, but the
        // calculation stays correct even if they were.
        var result = _calculator.Apply(250m, Promo(PromoDiscountType.Percentage, 150m));

        Assert.Equal(250m, result.DiscountAmount);
        Assert.Equal(0m, result.FinalTotal);
    }

    [Fact]
    public void PercentageDiscount_RoundsToTwoDecimals_AwayFromZero()
    {
        // 10% of 33.35 is 3.335, which rounds to 3.34.
        var result = _calculator.Apply(33.35m, Promo(PromoDiscountType.Percentage, 10m));

        Assert.Equal(3.34m, result.DiscountAmount);
        Assert.Equal(30.01m, result.FinalTotal);
    }

    [Fact]
    public void PercentageDiscount_OfASmallTotal_StaysWithinTheTotal()
    {
        var result = _calculator.Apply(7.50m, Promo(PromoDiscountType.Percentage, 33m));

        Assert.Equal(2.48m, result.DiscountAmount);
        Assert.Equal(5.02m, result.FinalTotal);
    }

    [Fact]
    public void Apply_ReturnsBaseDiscountAndFinalSeparately()
    {
        var result = _calculator.Apply(120m, Promo(PromoDiscountType.Fixed, 45.50m));

        Assert.Equal(120m, result.BaseTotal);
        Assert.Equal(45.50m, result.DiscountAmount);
        Assert.Equal(74.50m, result.FinalTotal);
        Assert.Equal(result.BaseTotal - result.DiscountAmount, result.FinalTotal);
    }
}
