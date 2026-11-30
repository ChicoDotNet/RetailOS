using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Sales;

namespace RetailOS.Application.Sales;

public enum PosStatus { Success, Denied, Invalid, NotFound, StaleProduct, PriceUnavailable, BusyCart }
public sealed record CartSnapshot(Guid Id, Guid ListId, IReadOnlyList<CartLine> Lines, decimal Total, bool RequiresApproval, IReadOnlyList<Guid> Held);
public sealed record PosResult(PosStatus Status, CartSnapshot? Cart);
public sealed record PosCheckoutResult(CheckoutResult Checkout, PosResult Workspace);

/// <summary>Authenticated in-memory training workspace. No sale commit or stock mutation.</summary>
public sealed class PosSession(ILocalIdentity identity, CatalogService catalog, PriceBookService prices, string token)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private CartWorkspace? workspace;
    private CheckoutCommand? pendingCheckout;

    private PosResult Result(PosStatus status)
    {
        var cart = workspace?.Current;
        return new(status, cart is null ? null : new CartSnapshot(cart.Id, cart.PriceListId, cart.Lines, cart.Total, cart.RequiresApproval, workspace!.Held));
    }

    private async Task<PosResult> ExecuteAsync(Func<Task<PosStatus>> action, CancellationToken ct, bool readOnly = false)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct) is null)
            { workspace = null; return Result(PosStatus.Denied); }
            if (pendingCheckout is not null && !readOnly) return Result(PosStatus.BusyCart);
            PosStatus status;
            try { status = await action(); }
            catch (Exception ex) when (ex is ArgumentException or OverflowException or InvalidOperationException or KeyNotFoundException)
            { status = PosStatus.Invalid; }
            if (status == PosStatus.Denied || await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct) is null)
            { workspace = null; return Result(PosStatus.Denied); }
            return Result(status);
        }
        finally { gate.Release(); }
    }

    /// <summary>Starts a POS session using the selected price list.</summary>
    public Task<PosResult> OpenAsync(Guid listId, CancellationToken ct = default) => ExecuteAsync(async () =>
    {
        if (workspace?.Current.PriceListId == listId) return PosStatus.Success;
        if (workspace is not null && (workspace.Current.Lines.Count != 0 || workspace.Held.Count != 0)) return PosStatus.BusyCart;
        var lists = await prices.ListsAsync(token, ct);
        if (lists.Status == PriceBookStatus.Denied) return PosStatus.Denied;
        if (lists.Value is null || !lists.Value.Any(x => x.Id == listId)) return PosStatus.NotFound;
        workspace = new CartWorkspace(listId);
        return PosStatus.Success;
    }, ct);

    /// <summary>Returns the current cart and suspended-cart state.</summary>
    public Task<PosResult> ReadAsync(CancellationToken ct = default) => ExecuteAsync(() =>
        Task.FromResult(workspace is null ? PosStatus.Invalid : PosStatus.Success), ct, readOnly: true);

    /// <summary>Attempts cash checkout of the current cart and returns its outcome.</summary>
    public async Task<PosCheckoutResult> CheckoutCashAsync(CheckoutService service, decimal cashReceived, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(service);
        await gate.WaitAsync(ct);
        try
        {
            if (await identity.AuthorizeAsync(token, LocalPermission.Checkout, ct) is null)
                return new(new(CheckoutStatus.Denied), Result(PosStatus.Denied));
            if (workspace is null || workspace.Current.Lines.Count == 0)
                return new(new(CheckoutStatus.Invalid), Result(PosStatus.Invalid));
            if (pendingCheckout is not null && pendingCheckout.CashReceived != cashReceived)
                return new(new(CheckoutStatus.Conflict), Result(PosStatus.BusyCart));
            var command = pendingCheckout ??= new CheckoutCommand(workspace.Current.Id, workspace.Current.PriceListId,
                workspace.Current.Lines, cashReceived);
            // Retain the exact command after an exception or unknown conflict. Never create a second sale ID for it.
            var outcome = await service.CommitAsync(token, command, ct);
            if (outcome.Status is CheckoutStatus.Success or CheckoutStatus.AlreadyRecorded)
            {
                workspace.Complete(command.SaleId);
                pendingCheckout = null;
            }
            else if (outcome.Status is not (CheckoutStatus.Conflict or CheckoutStatus.Denied))
                pendingCheckout = null;
            return new(outcome, Result(PosStatus.Success));
        }
        finally { gate.Release(); }
    }

    /// <summary>Finds the product by code and adds the requested quantity at the applicable price.</summary>
    public Task<PosResult> AddCodeAsync(string code, decimal quantity, CancellationToken ct = default) => ExecuteAsync(async () =>
    {
        if (workspace is null || quantity <= 0) return PosStatus.Invalid;
        var found = await FindAsync(code, ct);
        if (found.Status != PosStatus.Success || found.Product is null) return found.Status;
        var product = found.Product;
        var existing = workspace.Current.Lines.SingleOrDefault(x => x.Quote.ProductId == product.Product.Id);
        if (existing is not null && existing.Quote.ProductVersion != product.Version) return PosStatus.StaleProduct;
        return await QuoteAsync(product, (existing?.Quote.Quantity ?? 0m) + quantity, ct);
    }, ct);

    /// <summary>Changes the quantity of a cart line and refreshes its price.</summary>
    public Task<PosResult> SetQuantityAsync(Guid lineId, decimal quantity, CancellationToken ct = default) => ExecuteAsync(async () =>
    {
        if (workspace is null || quantity <= 0) return PosStatus.Invalid;
        var line = workspace.Current.Lines.SingleOrDefault(x => x.Id == lineId);
        if (line is null) return PosStatus.NotFound;
        var found = await FindAsync(line.Quote.Sku, ct);
        if (found.Status != PosStatus.Success || found.Product is null) return found.Status;
        if (found.Product.Product.Id != line.Quote.ProductId || found.Product.Version != line.Quote.ProductVersion)
            return PosStatus.StaleProduct;
        return await QuoteAsync(found.Product, quantity, ct);
    }, ct);

    private async Task<(PosStatus Status, ProductEntry? Product)> FindAsync(string code, CancellationToken ct)
    {
        var normalized = CatalogProduct.NormalizeCode(code);
        var search = await catalog.SearchAsync(token, normalized, limit: 100, ct: ct);
        if (search.Status == CatalogStatus.Denied) return (PosStatus.Denied, null);
        var matches = search.Value?.Where(x => x.Active &&
            (x.Product.Sku == normalized || x.Product.Barcodes.Contains(normalized, StringComparer.Ordinal))).ToArray();
        return matches is { Length: 1 } ? (PosStatus.Success, matches[0]) : (PosStatus.NotFound, null);
    }

    private async Task<PosStatus> QuoteAsync(ProductEntry product, decimal quantity, CancellationToken ct)
    {
        if (workspace is null) return PosStatus.Invalid;
        _ = product.Product.SaleToStock(quantity);
        var quote = await prices.QuoteAsync(token, product.Product.Id, workspace.Current.PriceListId, quantity, ct);
        if (quote.Status == PriceBookStatus.Denied) return PosStatus.Denied;
        if (quote.Status == PriceBookStatus.StaleProduct) return PosStatus.StaleProduct;
        if (quote.Value is not { } value) return PosStatus.PriceUnavailable;
        if (value.ProductId != product.Product.Id || value.ProductVersion != product.Version) return PosStatus.StaleProduct;
        workspace.Current.SetQuote(new(value.ProductId, value.ProductVersion, workspace.Current.PriceListId, value.RuleId, value.RuleVersion,
            product.Product.Sku, product.Product.Name, product.Product.SaleUnit.Symbol, quantity, value.UnitPrice, value.RequiresApproval));
        return PosStatus.Success;
    }

    /// <summary>Applies a discount to the specified cart line.</summary>
    public Task<PosResult> DiscountAsync(Guid lineId, decimal discount, CancellationToken ct = default) => ExecuteAsync(() =>
    {
        if (workspace is null) return Task.FromResult(PosStatus.Invalid);
        workspace.Current.SetDiscount(lineId, discount);
        return Task.FromResult(PosStatus.Success);
    }, ct);

    /// <summary>Removes the specified cart line.</summary>
    public Task<PosResult> RemoveAsync(Guid lineId, CancellationToken ct = default) => ExecuteAsync(() =>
        Task.FromResult(workspace?.Current.Remove(lineId) == true ? PosStatus.Success : PosStatus.NotFound), ct);

    /// <summary>Suspends the current cart for later retrieval.</summary>
    public Task<PosResult> HoldAsync(CancellationToken ct = default) => ExecuteAsync(() =>
    {
        if (workspace is null) return Task.FromResult(PosStatus.Invalid);
        workspace.Hold();
        return Task.FromResult(PosStatus.Success);
    }, ct);

    /// <summary>Restores the selected suspended cart.</summary>
    public Task<PosResult> ResumeAsync(Guid id, CancellationToken ct = default) => ExecuteAsync(() =>
    {
        if (workspace is null) return Task.FromResult(PosStatus.Invalid);
        if (workspace.Current.Lines.Count > 0) return Task.FromResult(PosStatus.BusyCart);
        return Task.FromResult(workspace.Resume(id) ? PosStatus.Success : PosStatus.NotFound);
    }, ct);
}
