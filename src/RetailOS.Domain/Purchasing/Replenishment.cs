namespace RetailOS.Domain.Purchasing;

public static class Replenishment
{
    /// <summary>Computes a nonnegative recommended quantity in purchase units, rounded up to the specified increment.</summary>
    public static decimal Suggest(decimal position, decimal reorderPoint, decimal target, decimal factor, decimal increment)
    {
        if (position < 0 || reorderPoint < 0 || target < reorderPoint || factor <= 0 || increment <= 0)
            throw new ArgumentOutOfRangeException(nameof(position));
        if (position > reorderPoint || position >= target) return 0m;
        return checked(decimal.Ceiling((target - position) / factor / increment) * increment);
    }
}
