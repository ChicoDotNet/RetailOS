namespace RetailOS.Domain.Pricing;

public enum PriceMethod { Fixed = 1, GrossMargin = 2, Markup = 3 }
public sealed record PriceQuote(decimal CostPerSaleUnit, decimal NetPrice, decimal? ActualMargin, bool RequiresApproval);

/// <summary>All prices and costs are net, in one currency, before transferred taxes.</summary>
public static class PriceQuoteCalculator
{
    /// <summary>Calculates a selling price from cost, unit conversion and price policy.</summary>
    public static PriceQuote Calculate(decimal costPerStockUnit, decimal stockUnitsPerSaleUnit,
        PriceMethod method, decimal value, decimal increment, decimal minimumMargin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(costPerStockUnit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stockUnitsPerSaleUnit);
        ValidateTerms(method, value, increment, minimumMargin);
        var cost = costPerStockUnit * stockUnitsPerSaleUnit;
        var price = method switch
        {
            PriceMethod.GrossMargin => MarginPrice.Calculate(cost, value, increment),
            PriceMethod.Markup => decimal.Ceiling(cost * (1m + value) / increment) * increment,
            PriceMethod.Fixed => decimal.Ceiling(value / increment) * increment,
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };
        decimal? margin = price == 0 ? null : (price - cost) / price;
        return new(cost, price, margin, margin is null || margin.Value < minimumMargin);
    }

    internal static void ValidateTerms(PriceMethod method, decimal value, decimal increment, decimal minimumMargin)
    {
        if (!Enum.IsDefined(method)) throw new ArgumentOutOfRangeException(nameof(method));
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(increment);
        ArgumentOutOfRangeException.ThrowIfNegative(minimumMargin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minimumMargin, 1m);
        if (method == PriceMethod.GrossMargin) ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value, 1m);
    }
}

/// <summary>Rule for a single product in a price list. Product/tenant filtering belongs to the calling service.</summary>
public sealed record PriceRule(Guid Id, Guid PriceListId, Guid? BranchId, int Version,
    decimal MinimumQuantity, DateTimeOffset ValidFrom, DateTimeOffset? ValidUntil, PriceMethod Method,
    decimal Value, decimal Increment, decimal MinimumMargin);
public enum PriceResolutionStatus { Found, NotFound, Ambiguous }
public sealed record PriceResolution(PriceResolutionStatus Status, PriceRule? Rule);

public static class PriceRuleResolver
{
    /// <summary>Selects the applicable price rule for the requested list, branch, quantity and time.</summary>
    public static PriceResolution Resolve(IEnumerable<PriceRule> rules, Guid priceListId, Guid branchId,
        decimal saleQuantity, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (priceListId == Guid.Empty || branchId == Guid.Empty) throw new ArgumentException("Price list and branch are required.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(saleQuantity);
        var relevant = rules.Where(r => r.PriceListId == priceListId && (r.BranchId is null || r.BranchId == branchId)).ToArray();
        foreach (var rule in relevant)
        {
            if (rule.Id == Guid.Empty || rule.Version <= 0 || rule.MinimumQuantity < 0 ||
                (rule.ValidUntil is { } until && until <= rule.ValidFrom))
                throw new ArgumentException("Malformed pricing rule.");
            PriceQuoteCalculator.ValidateTerms(rule.Method, rule.Value, rule.Increment, rule.MinimumMargin);
        }
        var ranked = relevant.Where(r => r.MinimumQuantity <= saleQuantity && r.ValidFrom <= now &&
                (r.ValidUntil is null || now < r.ValidUntil.Value))
            .OrderByDescending(r => r.BranchId.HasValue).ThenByDescending(r => r.MinimumQuantity)
            .ThenByDescending(r => r.ValidFrom).ThenByDescending(r => r.Version).Take(2).ToArray();
        if (ranked.Length == 0) return new(PriceResolutionStatus.NotFound, null);
        var best = ranked[0];
        if (ranked.Length == 2 && best.BranchId.HasValue == ranked[1].BranchId.HasValue &&
            best.MinimumQuantity == ranked[1].MinimumQuantity && best.ValidFrom == ranked[1].ValidFrom &&
            best.Version == ranked[1].Version)
            return new(PriceResolutionStatus.Ambiguous, null);
        return new(PriceResolutionStatus.Found, best);
    }
}
