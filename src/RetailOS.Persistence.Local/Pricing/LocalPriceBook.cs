using RetailOS.Application.Catalog;
using RetailOS.Application.Pricing;

namespace RetailOS.Persistence.Local.Pricing;

public sealed class LocalPriceBook(LocalStore store) : IPriceBookRepository
{
    public Task<PriceBookResult<PriceListInfo>> CreateListAsync(CatalogActor actor, string name, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
    public Task<IReadOnlyList<PriceListInfo>> ListsAsync(Guid tenantId, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
    public Task<PriceBookResult<StoredPrice>> AddRuleAsync(CatalogActor actor, Guid branchId, PriceDraft draft, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
    public Task<PriceBookResult<SalePrice>> QuoteAsync(Guid tenantId, Guid branchId, Guid productId, Guid listId, decimal quantity, DateTimeOffset now, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
}
