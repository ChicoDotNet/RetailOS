namespace RetailOS.Domain.Pricing;

public enum PriceMethod { Fixed = 1, GrossMargin = 2, Markup = 3 }
public sealed record PriceQuote(decimal CostPerSaleUnit, decimal NetPrice, decimal? ActualMargin, bool RequiresApproval);

public static class PriceQuoteCalculator
{
    public static PriceQuote Calculate(decimal costPerStockUnit, decimal stockUnitsPerSaleUnit,
        PriceMethod method, decimal value, decimal increment, decimal minimumMargin)
        => throw new NotImplementedException("I08 RED: price quote");
}

public sealed record PriceRule(Guid Id, Guid PriceListId, Guid? BranchId, int Version,
    decimal MinimumQuantity, DateTimeOffset ValidFrom, DateTimeOffset? ValidUntil, PriceMethod Method,
    decimal Value, decimal Increment, decimal MinimumMargin);
public enum PriceResolutionStatus { Found, NotFound, Ambiguous }
public sealed record PriceResolution(PriceResolutionStatus Status, PriceRule? Rule);

public static class PriceRuleResolver
{
    public static PriceResolution Resolve(IEnumerable<PriceRule> rules, Guid priceListId, Guid branchId,
        decimal saleQuantity, DateTimeOffset now)
        => throw new NotImplementedException("I08 RED: deterministic rule resolution");
}
