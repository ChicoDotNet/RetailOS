using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

/// <summary>Independent product and supplier relationship; supplier SKU is an optional external reference.</summary>
public sealed record ProductSupplierDraft(Guid ProductId, Guid SupplierId, string? SupplierSku);
public sealed record ProductSupplierInfo(Guid ProductId, Guid SupplierId, string SupplierName, string? SupplierSku,
    Guid RecordedBy, DateTimeOffset RecordedAtUtc);
public enum ProcurementRequestStatus { Draft = 1, Released = 2, Closed = 3, Cancelled = 4 }
/// <summary>Single-product internal requisition with explicit suppliers to invite; quantity uses current purchase unit.</summary>
public sealed record ProcurementRequestDraft(Guid Id, Guid ProductId, int ProductVersion, decimal Quantity,
    DateOnly ResponseDeadline, string Purpose, IReadOnlyList<Guid> SupplierIds);
public sealed record ProcurementCandidate(Guid SupplierId, string SupplierName, string? SupplierSku);
public sealed record ProcurementRequestInfo(Guid Id, Guid ProductId, int ProductVersion, string Sku, string ProductName,
    decimal Quantity, string PurchaseUnit, decimal PurchaseFactorToStock, DateOnly ResponseDeadline,
    string Purpose, IReadOnlyList<ProcurementCandidate> Suppliers, ProcurementRequestStatus Status,
    Guid CreatedBy, DateTimeOffset CreatedAtUtc, Guid? ReleasedBy, DateTimeOffset? ReleasedAtUtc, string? ReleaseReason,
    Guid? CompletedBy, DateTimeOffset? CompletedAtUtc, string? CompletionReason);

/// <summary>Historical response association and its original recording actor and time.</summary>
public sealed record ProcurementReplyInfo(SupplierOfferInfo Offer, Guid RecordedBy, DateTimeOffset RecordedAtUtc);

public interface IProcurementRepository
{
    /// <summary>Registers an independent, branch-scoped product-supplier relationship.</summary>
    Task<InventoryResult<ProductSupplierInfo>> LinkAsync(CatalogActor actor, BranchScope scope, ProductSupplierDraft draft, CancellationToken ct);
    /// <summary>Lists registered relationships for the product and branch.</summary>
    Task<InventoryResult<IReadOnlyList<ProductSupplierInfo>>> ListLinksAsync(BranchScope scope, Guid productId, CancellationToken ct);
    /// <summary>Creates an immutable requisition draft with a snapshot of selected suppliers and units.</summary>
    Task<InventoryResult<ProcurementRequestInfo>> CreateAsync(CatalogActor actor, BranchScope scope, ProcurementRequestDraft draft, CancellationToken ct);
    /// <summary>Performs an audited state transition, never dispatching a message or creating an order.</summary>
    Task<InventoryResult<ProcurementRequestInfo>> TransitionAsync(CatalogActor actor, BranchScope scope, Guid requestId,
        ProcurementRequestStatus target, string reason, CancellationToken ct);
    /// <summary>Attaches a recorded offer to one released request after checking its invited supplier and product version.</summary>
    Task<InventoryResult<SupplierOfferInfo>> AttachOfferAsync(CatalogActor actor, BranchScope scope, Guid requestId, Guid offerId, CancellationToken ct);
    /// <summary>Lists all attached responses for an authorized request, including withdrawn and expired offers after closure.</summary>
    Task<InventoryResult<IReadOnlyList<ProcurementReplyInfo>>> ListRepliesAsync(BranchScope scope, Guid requestId, CancellationToken ct);
    /// <summary>Compares only eligible offers explicitly attached to a released request.</summary>
    Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> CompareRepliesAsync(BranchScope scope, Guid requestId, DateOnly date, CancellationToken ct);
    /// <summary>Lists the latest 500 requisitions for a product in the branch.</summary>
    Task<InventoryResult<IReadOnlyList<ProcurementRequestInfo>>> ListRequestsAsync(BranchScope scope, Guid productId, CancellationToken ct);
}
public sealed class ProcurementService(ILocalIdentity identity, IProcurementRepository repository)
{
    private static CatalogActor Actor(AuthenticatedSession s) => new(s.Installation.Scope.TenantId, s.UserId);
    private static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max && !value.Any(char.IsControl);

    /// <summary>Links a supplier to a product independently of prices or purchase history.</summary>
    public async Task<InventoryResult<ProductSupplierInfo>> LinkAsync(string token, ProductSupplierDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.ProductId == Guid.Empty || draft.SupplierId == Guid.Empty ||
            (!string.IsNullOrWhiteSpace(draft.SupplierSku) && !Text(draft.SupplierSku, 100)))
            return new(InventoryStatus.Invalid, null);
        return await repository.LinkAsync(Actor(s), s.Installation.Scope, draft with
            { SupplierSku = string.IsNullOrWhiteSpace(draft.SupplierSku) ? null : draft.SupplierSku.Trim() }, ct);
    }
    /// <summary>Lists known supplier relationships for the authorized branch.</summary>
    public async Task<InventoryResult<IReadOnlyList<ProductSupplierInfo>>> ListLinksAsync(string token, Guid productId, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ListLinksAsync(s.Installation.Scope, productId, ct);
    }
    /// <summary>Creates an internal draft; requires 1–50 explicitly linked suppliers, no external dispatch.</summary>
    public async Task<InventoryResult<ProcurementRequestInfo>> CreateAsync(string token, ProcurementRequestDraft draft, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.Id == Guid.Empty || draft.ProductId == Guid.Empty || draft.ProductVersion <= 0 ||
            draft.Quantity <= 0 || draft.ResponseDeadline == default || !Text(draft.Purpose, 250) ||
            draft.SupplierIds is null || draft.SupplierIds.Count is < 1 or > 50 ||
            draft.SupplierIds.Any(x => x == Guid.Empty) || draft.SupplierIds.Distinct().Count() != draft.SupplierIds.Count)
            return new(InventoryStatus.Invalid, null);
        try
        {
            return await repository.CreateAsync(Actor(s), s.Installation.Scope, draft with
            { Purpose = draft.Purpose.Trim(), SupplierIds = draft.SupplierIds.OrderBy(x => x).ToArray() }, ct);
        }
        catch (OverflowException) { return new(InventoryStatus.Invalid, null); }
    }
    /// <summary>Explicitly releases, closes or cancels a requisition with a mandatory audit reason.</summary>
    public async Task<InventoryResult<ProcurementRequestInfo>> TransitionAsync(string token, Guid requestId,
        ProcurementRequestStatus target, string reason, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (requestId == Guid.Empty || target is not (ProcurementRequestStatus.Released or ProcurementRequestStatus.Closed or ProcurementRequestStatus.Cancelled)
            || !Text(reason, 250)) return new(InventoryStatus.Invalid, null);
        return await repository.TransitionAsync(Actor(s), s.Installation.Scope, requestId, target, reason.Trim(), ct);
    }
    /// <summary>Lists recent requests scoped to the authorized branch and product.</summary>
    public async Task<InventoryResult<IReadOnlyList<ProcurementRequestInfo>>> ListRequestsAsync(string token, Guid productId, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ListRequestsAsync(s.Installation.Scope, productId, ct);
    }

    /// <summary>Associates a recorded quote with an authorized released request; does not place an order.</summary>
    public async Task<InventoryResult<SupplierOfferInfo>> AttachOfferAsync(string token, Guid requestId, Guid offerId, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (requestId == Guid.Empty || offerId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.AttachOfferAsync(Actor(s), s.Installation.Scope, requestId, offerId, ct);
    }

    /// <summary>Compares eligible replies for the requested quantity and date without mixing unrelated quotes.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> CompareRepliesAsync(string token, Guid requestId, DateOnly date, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (requestId == Guid.Empty || date == default) return new(InventoryStatus.Invalid, null);
        return await repository.CompareRepliesAsync(s.Installation.Scope, requestId, date, ct);
    }

    /// <summary>Reads response association history regardless of request state, without adjudicating or creating an order.</summary>
    public async Task<InventoryResult<IReadOnlyList<ProcurementReplyInfo>>> ListRepliesAsync(string token, Guid requestId, CancellationToken ct = default)
    {
        var s = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (s is null) return new(InventoryStatus.Denied, null);
        if (requestId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return await repository.ListRepliesAsync(s.Installation.Scope, requestId, ct);
    }
}
