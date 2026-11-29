namespace RetailOS.Domain.Pricing;

/// <summary>Net price before transferred taxes; margin is a fraction (0.40 = 40%).</summary>
public static class MarginPrice
{
    public static decimal Calculate(decimal cost, decimal margin, decimal increment)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(margin, 1m);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(increment);
        return decimal.Ceiling(cost / (1m - margin) / increment) * increment;
    }
}
