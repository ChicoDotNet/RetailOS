using RetailOS.Application.Catalog;
using RetailOS.Domain.Pricing;

namespace RetailOS.Application.Pricing;

public sealed record PriceListInfo(Guid Id, string Name);
public sealed record PriceDraft(Guid ProductId, int ProductVersion, Guid ListId, bool BranchOnly,
    decimal CostPerStockUnit, PriceMethod Method, decimal Value, decimal Increment, decimal MinimumMargin,
    decimal MinimumQuantity, DateTimeOffset ValidFrom, DateTimeOffset? ValidUntil = null);
public sealed record StoredPrice(Guid ProductId, int ProductVersion, decimal CostPerStockUnit, PriceRule Rule);
public sealed record SalePrice(Guid ProductId, int ProductVersion, Guid RuleId, int RuleVersion,
    decimal UnitPrice, bool RequiresApproval);
public enum PriceBookStatus { Success, Denied, Invalid, Duplicate, NotFound, StaleProduct, Ambiguous }
public sealed record PriceBookResult<T>(PriceBookStatus Status, T? Value) where T : class;

public interface IPriceBookRepository
{
    /// <summary>Creates a named price list in the authorized tenant.</summary>
    Task<PriceBookResult<PriceListInfo>> CreateListAsync(CatalogActor actor, string name, CancellationToken ct = default);
    /// <summary>Lists available price lists for the tenant.</summary>
    Task<IReadOnlyList<PriceListInfo>> ListsAsync(Guid tenantId, CancellationToken ct = default);
    /// <summary>Adds a price rule with its applicable scope and product version.</summary>
    Task<PriceBookResult<StoredPrice>> AddRuleAsync(CatalogActor actor, Guid branchId, PriceDraft draft, CancellationToken ct = default);
    /// <summary>Calculates a quantity-specific price using applicable rules and validity dates.</summary>
    Task<PriceBookResult<SalePrice>> QuoteAsync(Guid tenantId, Guid branchId, Guid productId, Guid listId, decimal quantity, DateTimeOffset now, CancellationToken ct = default);
}
