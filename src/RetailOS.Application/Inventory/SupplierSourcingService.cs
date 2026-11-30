using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

/// <summary>Manually recorded supplier quotation, in the product's current purchase unit, net MXN before taxes and freight.</summary>
public sealed record SupplierOfferDraft(Guid Id, Guid ProductId, int ProductVersion, Guid SupplierId, string Reference,
    decimal UnitCost, decimal MinimumQuantity, DateOnly ValidFrom, DateOnly ValidUntil, int LeadDays);
public sealed record SupplierOfferInfo(Guid Id, Guid ProductId, int ProductVersion, Guid SupplierId, string SupplierName,
    string Reference, decimal UnitCost, decimal MinimumQuantity, DateOnly ValidFrom, DateOnly ValidUntil,
    int LeadDays, string PurchaseUnit, decimal PurchaseFactorToStock,
    string? WithdrawalReason = null, Guid? WithdrawnBy = null, DateTimeOffset? WithdrawnAtUtc = null)
{
    public decimal CostPerStockUnit => UnitCost / PurchaseFactorToStock;
}
/// <summary>Advisory stock position and replenishment in frozen current purchase units; no mutation.</summary>
public sealed record ReplenishmentSuggestion(decimal OnHand, decimal Incoming, decimal Position, decimal PurchaseQuantity,
    decimal ProjectedStock, string StockUnit, string PurchaseUnit, bool RequiresReview);
public interface ISupplierSourcingRepository
{
    /// <summary>Records one immutable supplier offer for the authorized branch, with idempotent replay.</summary>
    Task<InventoryResult<SupplierOfferInfo>> RecordAsync(CatalogActor actor, BranchScope scope, SupplierOfferDraft draft, CancellationToken ct);
    /// <summary>Withdraws an existing offer with an audit reason, never deleting historical quotation data.</summary>
    Task<InventoryResult<SupplierOfferInfo>> WithdrawAsync(CatalogActor actor, BranchScope scope, Guid offerId, string reason, CancellationToken ct);
    /// <summary>Lists offers for a product, including historical and incompatible offers, in the authorized branch.</summary>
    Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> ListAsync(BranchScope scope, Guid productId, CancellationToken ct);
    /// <summary>Calculates a stock-position suggestion using the current branch's open purchase orders and stock.</summary>
    Task<InventoryResult<ReplenishmentSuggestion>> SuggestAsync(BranchScope scope, Guid productId,
        decimal reorderPoint, decimal target, decimal purchaseIncrement, CancellationToken ct);
    /// <summary>Compares eligible current-version offers for the requested purchase quantity and date.</summary>
    Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> CompareAsync(BranchScope scope, Guid productId, decimal quantity, DateOnly date, CancellationToken ct);
}
public sealed class SupplierSourcingService(ILocalIdentity identity, ISupplierSourcingRepository repository)
{
    /// <summary>Records a supplier quote without creating an order, inventory or liability.</summary>
    public async Task<InventoryResult<SupplierOfferInfo>> RecordAsync(string token, SupplierOfferDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.Id == Guid.Empty || draft.ProductId == Guid.Empty || draft.SupplierId == Guid.Empty ||
            draft.ProductVersion <= 0 || string.IsNullOrWhiteSpace(draft.Reference) || draft.Reference.Trim().Length > 100 ||
            draft.Reference.Any(char.IsControl) || draft.UnitCost <= 0 || draft.MinimumQuantity <= 0 ||
            draft.ValidFrom == default || draft.ValidUntil < draft.ValidFrom || draft.LeadDays is < 0 or > 365)
            return new(InventoryStatus.Invalid, null);
        try
        {
            _ = checked(draft.UnitCost * draft.MinimumQuantity);
            return await repository.RecordAsync(new(s.Installation.Scope.TenantId, s.UserId), s.Installation.Scope,
                draft with { Reference = draft.Reference.Trim().ToUpperInvariant() }, ct);
        }
        catch (OverflowException) { return new(InventoryStatus.Invalid, null); }
    }
    /// <summary>Lists historical quotations for an authorized product; no quote is automatically selected.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> ListAsync(string token, Guid productId, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ListAsync(s.Installation.Scope, productId, ct);
    }
    /// <summary>Returns one best eligible quote per supplier, ranked by net cost then lead time, for the current product version.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> CompareAsync(string token, Guid productId, decimal quantity, DateOnly date, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty || quantity <= 0 || date == default) return new(InventoryStatus.Invalid, null);
        return await repository.CompareAsync(s.Installation.Scope, productId, quantity, date, ct);
    }

    /// <summary>Suggests a purchase quantity from current stock and incoming goods; thresholds are in stock units and increment in purchase units.</summary>
    public async Task<InventoryResult<ReplenishmentSuggestion>> SuggestAsync(string token, Guid productId,
        decimal reorderPoint, decimal target, decimal purchaseIncrement, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty || reorderPoint < 0 || target < reorderPoint || purchaseIncrement <= 0)
            return new(InventoryStatus.Invalid, null);
        try { return await repository.SuggestAsync(s.Installation.Scope, productId, reorderPoint, target, purchaseIncrement, ct); }
        catch (OverflowException) { return new(InventoryStatus.Invalid, null); }
    }

    /// <summary>Withdraws a quote in the authorized branch, excluding it from future comparisons while preserving history.</summary>
    public async Task<InventoryResult<SupplierOfferInfo>> WithdrawAsync(string token, Guid offerId, string reason, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (offerId == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 250 || reason.Any(char.IsControl))
            return new(InventoryStatus.Invalid, null);
        return await repository.WithdrawAsync(new(s.Installation.Scope.TenantId, s.UserId), s.Installation.Scope, offerId, reason.Trim(), ct);
    }
}
