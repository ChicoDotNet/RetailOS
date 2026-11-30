using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Domain.Pricing;

namespace RetailOS.Application.Pricing;

public sealed class PriceBookService(ILocalIdentity identity, IPriceBookRepository repository, TimeProvider? clock = null)
{
    private readonly TimeProvider time = clock ?? TimeProvider.System;
    private static CatalogActor Actor(AuthenticatedSession session) => new(session.Installation.Scope.TenantId, session.UserId);

    /// <summary>Creates a named price list in the authorized tenant.</summary>
    public async Task<PriceBookResult<PriceListInfo>> CreateListAsync(string token, string name, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(PriceBookStatus.Denied, null);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100) return new(PriceBookStatus.Invalid, null);
        return await repository.CreateListAsync(Actor(session), name.Trim(), ct);
    }

    /// <summary>Lists available price lists for the tenant.</summary>
    public async Task<PriceBookResult<IReadOnlyList<PriceListInfo>>> ListsAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ReadCatalog, ct);
        return session is null ? new(PriceBookStatus.Denied, null)
            : new(PriceBookStatus.Success, await repository.ListsAsync(session.Installation.Scope.TenantId, ct));
    }

    /// <summary>Adds a price rule with its applicable scope and product version.</summary>
    public async Task<PriceBookResult<StoredPrice>> AddRuleAsync(string token, PriceDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(PriceBookStatus.Denied, null);
        if (draft is null || draft.ProductId == Guid.Empty || draft.ListId == Guid.Empty || draft.ProductVersion <= 0 ||
            draft.MinimumQuantity < 0 || (draft.ValidUntil is { } until && until <= draft.ValidFrom))
            return new(PriceBookStatus.Invalid, null);
        try { _ = PriceQuoteCalculator.Calculate(draft.CostPerStockUnit, 1m, draft.Method, draft.Value, draft.Increment, draft.MinimumMargin); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(PriceBookStatus.Invalid, null); }
        return await repository.AddRuleAsync(Actor(session), session.Installation.Scope.BranchId, draft, ct);
    }

    /// <summary>Calculates a quantity-specific price using applicable rules and validity dates.</summary>
    public async Task<PriceBookResult<SalePrice>> QuoteAsync(string token, Guid productId, Guid listId, decimal quantity, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ReadCatalog, ct);
        if (session is null) return new(PriceBookStatus.Denied, null);
        if (productId == Guid.Empty || listId == Guid.Empty || quantity <= 0) return new(PriceBookStatus.Invalid, null);
        return await repository.QuoteAsync(session.Installation.Scope.TenantId, session.Installation.Scope.BranchId, productId, listId, quantity, time.GetUtcNow(), ct);
    }
}
