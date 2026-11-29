using RetailOS.Application.Identity;

namespace RetailOS.Application.Pricing;

public sealed class PriceBookService(ILocalIdentity identity, IPriceBookRepository repository, TimeProvider? clock = null)
{
    public Task<PriceBookResult<PriceListInfo>> CreateListAsync(string token, string name, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
    public Task<PriceBookResult<IReadOnlyList<PriceListInfo>>> ListsAsync(string token, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
    public Task<PriceBookResult<StoredPrice>> AddRuleAsync(string token, PriceDraft draft, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
    public Task<PriceBookResult<SalePrice>> QuoteAsync(string token, Guid productId, Guid listId, decimal quantity, CancellationToken ct = default) => throw new NotImplementedException("I08 RED");
}
