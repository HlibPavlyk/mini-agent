namespace Shop;

public class PriceCalculatorTests
{
    [Fact]
    public void TenPercentOff_100_Is_90() =>
        Assert.Equal(90m, PriceCalculator.ApplyDiscount(100m, 10));

    [Fact]
    public void ZeroPercent_KeepsPrice() =>
        Assert.Equal(200m, PriceCalculator.ApplyDiscount(200m, 0));

    [Fact]
    public void HundredPercent_IsFree() =>
        Assert.Equal(0m, PriceCalculator.ApplyDiscount(50m, 100));

    [Fact]
    public void InvalidPercent_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PriceCalculator.ApplyDiscount(10m, 150));
}
