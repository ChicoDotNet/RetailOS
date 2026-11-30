using RetailOS.Application.Branch;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;

namespace RetailOS.Application.Sales;

public interface IPosReadBackend
{
    /// <summary>Checks whether the current user context remains authorized for checkout operations.</summary>
    Task<bool> IsAuthorizedAsync(CancellationToken ct = default);
    /// <summary>Lists available price lists for the current POS context.</summary>
    Task<PriceBookResult<IReadOnlyList<PriceListInfo>>> ListsAsync(CancellationToken ct = default);
    /// <summary>Searches active products in the current POS context.</summary>
    Task<CatalogResult<IReadOnlyList<ProductEntry>>> SearchAsync(string query, int limit, CancellationToken ct = default);
    /// <summary>Quotes the effective product price for the selected list and quantity.</summary>
    Task<PriceBookResult<SalePrice>> QuoteAsync(Guid productId, Guid listId, decimal quantity, CancellationToken ct = default);
}

public interface IPosCheckoutBackend
{
    /// <summary>Commits the exact checkout command, preserving its sale identifier for idempotent retries.</summary>
    Task<CheckoutResult> CommitAsync(CheckoutCommand command, CancellationToken ct = default);
}

public sealed class LocalPosReadBackend(ILocalIdentity identity, CatalogService catalog, PriceBookService prices, string token) : IPosReadBackend
{
    /// <inheritdoc/>
    public async Task<bool> IsAuthorizedAsync(CancellationToken ct = default) =>
        await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct) is not null;

    /// <inheritdoc/>
    public Task<PriceBookResult<IReadOnlyList<PriceListInfo>>> ListsAsync(CancellationToken ct = default) =>
        prices.ListsAsync(token, ct);

    /// <inheritdoc/>
    public Task<CatalogResult<IReadOnlyList<ProductEntry>>> SearchAsync(string query, int limit, CancellationToken ct = default) =>
        catalog.SearchAsync(token, query, limit: limit, ct: ct);

    /// <inheritdoc/>
    public Task<PriceBookResult<SalePrice>> QuoteAsync(Guid productId, Guid listId, decimal quantity, CancellationToken ct = default) =>
        prices.QuoteAsync(token, productId, listId, quantity, ct);
}

public sealed class LocalPosCheckoutBackend(CheckoutService checkout, string token) : IPosCheckoutBackend
{
    /// <inheritdoc/>
    public Task<CheckoutResult> CommitAsync(CheckoutCommand command, CancellationToken ct = default) =>
        checkout.CommitAsync(token, command, ct);
}

public sealed class BranchPosBackend(BranchServiceClient client) : IPosReadBackend, IPosCheckoutBackend
{
    /// <inheritdoc/>
    public Task<bool> IsAuthorizedAsync(CancellationToken ct = default) => Task.FromResult(client.HasUserSession);

    /// <inheritdoc/>
    public async Task<PriceBookResult<IReadOnlyList<PriceListInfo>>> ListsAsync(CancellationToken ct = default)
    {
        try { return new(PriceBookStatus.Success, await client.PriceListsAsync(ct)); }
        catch (UnauthorizedAccessException) { return new(PriceBookStatus.Denied, null); }
    }

    /// <inheritdoc/>
    public async Task<CatalogResult<IReadOnlyList<ProductEntry>>> SearchAsync(string query, int limit, CancellationToken ct = default)
    {
        try
        {
            var rows = await client.SearchAsync(query, ct);
            return new(CatalogStatus.Success, rows.Take(limit).ToArray());
        }
        catch (UnauthorizedAccessException) { return new(CatalogStatus.Denied, null); }
    }

    /// <inheritdoc/>
    public async Task<PriceBookResult<SalePrice>> QuoteAsync(Guid productId, Guid listId, decimal quantity, CancellationToken ct = default)
    {
        try { return new(PriceBookStatus.Success, await client.QuoteAsync(productId, listId, quantity, ct)); }
        catch (UnauthorizedAccessException) { return new(PriceBookStatus.Denied, null); }
    }

    /// <inheritdoc/>
    public async Task<CheckoutResult> CommitAsync(CheckoutCommand command, CancellationToken ct = default)
    {
        try { return await client.CheckoutAsync(command, ct); }
        catch (UnauthorizedAccessException) { return new(CheckoutStatus.Denied); }
    }
}
