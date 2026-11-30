using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

/// <summary>Physical return of one original receipt line, expressed in its historical purchase unit.</summary>
public sealed record SupplierReturnDraft(Guid Id, Guid ReceiptId, Guid OrderLineId, decimal Quantity, string Reason);
public sealed record SupplierReturnInfo(Guid Id, Guid ReceiptId, Guid OrderId, Guid OrderLineId, Guid ProductId,
    decimal Quantity, string PurchaseUnit, decimal StockQuantity, decimal NetAmount, string Reason,
    Guid ActorId, DateTimeOffset RecordedAtUtc, Guid MovementId);
public interface ISupplierReturnRepository
{
    /// <summary>Atomically records a physical return and its compensating stock movement without altering the original receipt or payable.</summary>
    Task<InventoryResult<SupplierReturnInfo>> RecordAsync(CatalogActor actor, BranchScope scope, SupplierReturnDraft draft, CancellationToken ct);
    /// <summary>Lists physical returns against an original receipt in the authorized branch.</summary>
    Task<InventoryResult<IReadOnlyList<SupplierReturnInfo>>> ListAsync(BranchScope scope, Guid receiptId, CancellationToken ct);
}
public sealed class SupplierReturnService(ILocalIdentity identity, ISupplierReturnRepository repository)
{
    /// <summary>Records a receipt-bound return for a user authorized to manage purchases and inventory.</summary>
    public async Task<InventoryResult<SupplierReturnInfo>> RecordAsync(string token, SupplierReturnDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        var stock = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
        if (s is null || stock is null || s.UserId != stock.UserId || s.Installation.Scope != stock.Installation.Scope)
            return new(InventoryStatus.Denied, null);
        if (draft is null || draft.Id == Guid.Empty || draft.ReceiptId == Guid.Empty || draft.OrderLineId == Guid.Empty ||
            draft.Quantity <= 0 || string.IsNullOrWhiteSpace(draft.Reason) || draft.Reason.Trim().Length > 250 || draft.Reason.Any(char.IsControl))
            return new(InventoryStatus.Invalid, null);
        try { return await repository.RecordAsync(new(s.Installation.Scope.TenantId, s.UserId), s.Installation.Scope,
            draft with { Reason = draft.Reason.Trim() }, ct); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(InventoryStatus.Invalid, null); }
    }
    /// <summary>Reads return history for an authorized receipt, without changing stock or financial records.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierReturnInfo>>> ListAsync(string token, Guid receiptId, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (receiptId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ListAsync(s.Installation.Scope, receiptId, ct);
    }
}
