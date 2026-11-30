using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Domain.Inventory;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

/// <summary>Derives tenant, branch, device and actor from the authorized local session.</summary>
public sealed class InventoryPurchasingService(ILocalIdentity identity, IInventoryPurchasingRepository repository)
{
    private static CatalogActor Actor(AuthenticatedSession session) => new(session.Installation.Scope.TenantId, session.UserId);

    /// <summary>Creates a supplier in the authorized tenant.</summary>
    public async Task<InventoryResult<SupplierInfo>> CreateSupplierAsync(string token, SupplierDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (draft is null) return new(InventoryStatus.Invalid, null);
        try { return await repository.CreateSupplierAsync(Actor(session), draft, ct); }
        catch (ArgumentException) { return new(InventoryStatus.Invalid, null); }
    }

    /// <summary>Lists active suppliers for the tenant.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierInfo>>> ListSuppliersAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        return session is null ? new(InventoryStatus.Denied, null)
            : new(InventoryStatus.Success, await repository.ListSuppliersAsync(session.Installation.Scope.TenantId, ct));
    }

    /// <summary>Creates a purchase order for the authorized branch with validated product versions.</summary>
    public async Task<InventoryResult<PurchaseOrderInfo>> CreateOrderAsync(string token, PurchaseOrderDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.SupplierId == Guid.Empty || draft.OrderId == Guid.Empty || draft.Lines is null || draft.Lines.Count is < 1 or > 200 ||
            draft.Lines.Any(x => x is null || x.ProductId == Guid.Empty || x.ProductVersion <= 0 || x.Quantity <= 0 || x.UnitCostPerPurchaseUnit < 0) ||
            draft.Lines.Select(x => x.ProductId).Distinct().Count() != draft.Lines.Count)
            return new(InventoryStatus.Invalid, null);
        try
        {
            _ = draft.Lines.Sum(x => checked(x.Quantity * x.UnitCostPerPurchaseUnit));
            return await repository.CreateOrderAsync(Actor(session), session.Installation.Scope.BranchId, draft, ct);
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(InventoryStatus.Invalid, null); }
    }

    /// <summary>Cancels an order that has no receipts, recording the authenticated actor and mandatory reason.</summary>
    public async Task<InventoryResult<PurchaseOrderInfo>> CancelOrderAsync(string token, Guid orderId, string reason, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (orderId == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 250)
            return new(InventoryStatus.Invalid, null);
        return await repository.CancelOrderAsync(Actor(session), session.Installation.Scope.BranchId, orderId, reason.Trim(), ct);
    }

    /// <summary>Lists purchase orders in the branch.</summary>
    public async Task<InventoryResult<IReadOnlyList<PurchaseOrderInfo>>> ListOrdersAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        return session is null ? new(InventoryStatus.Denied, null)
            : new(InventoryStatus.Success, await repository.ListOrdersAsync(session.Installation.Scope.TenantId, session.Installation.Scope.BranchId, ct));
    }

    /// <summary>Records a purchase receipt and corresponding stock movements, using the receipt identifier to prevent duplication.</summary>
    public async Task<InventoryResult<PurchaseOrderInfo>> ReceiveAsync(string token, ReceiptCommand command, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (command is null || command.ReceiptId == Guid.Empty || command.OrderId == Guid.Empty ||
            command.Lines is null || command.Lines.Count is < 1 or > 200 ||
            command.Lines.Any(x => x is null || x.OrderLineId == Guid.Empty || x.Quantity <= 0) ||
            command.Lines.Select(x => x.OrderLineId).Distinct().Count() != command.Lines.Count)
            return new(InventoryStatus.Invalid, null);
        try { return await repository.ReceiveAsync(Actor(session), session.Installation.Scope, command, ct); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(InventoryStatus.Invalid, null); }
    }

    /// <summary>Lists receipt history and frozen net amounts for an order in the authorized branch.</summary>
    public async Task<InventoryResult<IReadOnlyList<PurchaseReceiptInfo>>> ListReceiptsAsync(string token, Guid orderId, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (orderId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ListReceiptsAsync(session.Installation.Scope.TenantId, session.Installation.Scope.BranchId, orderId, ct);
    }

    /// <summary>Returns up to 500 historical receipt costs, not unreceived purchase quotations, for the authorized branch.</summary>
    public async Task<InventoryResult<IReadOnlyList<PurchaseCostObservation>>> ListPurchaseCostsAsync(string token, Guid productId, int limit = 100, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty || limit is < 1 or > 500) return new(InventoryStatus.Invalid, null);
        return await repository.ListPurchaseCostsAsync(session.Installation.Scope.TenantId,
            session.Installation.Scope.BranchId, productId, limit, ct);
    }

    /// <summary>Records an authorized opening or adjustment movement without allowing negative stock.</summary>
    public async Task<InventoryResult<StockInfo>> AdjustAsync(string token, StockAdjustmentDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.MovementId == Guid.Empty || draft.ProductId == Guid.Empty || draft.ProductVersion <= 0 ||
            draft.Kind is not (InventoryMovementKind.Opening or InventoryMovementKind.AdjustmentIn or InventoryMovementKind.AdjustmentOut) ||
            draft.Quantity <= 0 || string.IsNullOrWhiteSpace(draft.Reason) || draft.Reason.Trim().Length > 250 ||
            draft.CostPerStockUnit is < 0m)
            return new(InventoryStatus.Invalid, null);
        try { return await repository.AdjustAsync(Actor(session), session.Installation.Scope, draft, ct); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(InventoryStatus.Invalid, null); }
    }

    /// <summary>Retrieves the stock balance of a product in the branch.</summary>
    public async Task<InventoryResult<StockInfo>> GetStockAsync(string token, Guid productId, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
        return session is null ? new(InventoryStatus.Denied, null)
            : await repository.GetStockAsync(session.Installation.Scope.TenantId, session.Installation.Scope.BranchId, productId, ct);
    }

    /// <summary>Retrieves a bounded list of stock ledger movements for the product.</summary>
    public async Task<InventoryResult<IReadOnlyList<StockMovementInfo>>> GetLedgerAsync(string token, Guid productId, int limit = 100, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty || limit is < 1 or > 500) return new(InventoryStatus.Invalid, null);
        return new(InventoryStatus.Success, await repository.GetLedgerAsync(session.Installation.Scope.TenantId, session.Installation.Scope.BranchId, productId, limit, ct));
    }
}
