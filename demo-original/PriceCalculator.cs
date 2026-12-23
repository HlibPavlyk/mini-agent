namespace Shop;

public static class PriceCalculator
{
    /// <summary>Returns the price after the discount. percent is the discount in percent (0..100).</summary>
    public static decimal ApplyDiscount(decimal price, int percent)
    {
        if (percent < 0 || percent > 100)
            throw new ArgumentOutOfRangeException(nameof(percent));

        return price * (100 + percent) / 100;
    }
}
