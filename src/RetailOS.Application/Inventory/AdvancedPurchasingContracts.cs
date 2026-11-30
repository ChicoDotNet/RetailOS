using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;

namespace RetailOS.Application.Inventory;

public sealed record SupplierProductTermsDraft(Guid SupplierId, Guid ProductId, int ProductVersion, int ExpectedVersion,
    string? SupplierSku, decimal UnitCostPerPurchaseUnit, decimal MinimumOrderQuantity, int LeadTimeDays,
    bool Preferred, bool Active);

public sealed record SupplierProductTermsInfo(Guid SupplierId, string SupplierName, Guid ProductId, int ProductVersion,
    string? SupplierSku, decimal UnitCostPerPurchaseUnit, decimal MinimumOrderQuantity, int LeadTimeDays,
    bool Preferred, bool Active, int Version, DateTimeOffset UpdatedAtUtc);

public sealed record SupplierCostHistoryInfo(Guid SupplierId, Guid ProductId, int TermsVersion,
    decimal UnitCostPerPurchaseUnit, decimal MinimumOrderQuantity, int LeadTimeDays, bool Preferred,
    Guid ActorId, DateTimeOffset ChangedAtUtc);

public interface IAdvancedPurchasingRepository
{
    /// <summary>Creates or updates one supplier-product commercial condition using optimistic versioning and a single preferred supplier per product.</summary>
    Task<InventoryResult<SupplierProductTermsInfo>> SaveTermsAsync(CatalogActor actor, SupplierProductTermsDraft draft, CancellationToken ct = default);
    /// <summary>Lists active and inactive supplier conditions for a product, preferred first and then lower cost.</summary>
    Task<IReadOnlyList<SupplierProductTermsInfo>> ListTermsAsync(Guid tenantId, Guid productId, CancellationToken ct = default);
    /// <summary>Returns the bounded historical commercial conditions recorded for a supplier-product relationship.</summary>
    Task<IReadOnlyList<SupplierCostHistoryInfo>> CostHistoryAsync(Guid tenantId, Guid supplierId, Guid productId, int limit, CancellationToken ct = default);
}

public sealed class AdvancedPurchasingService(ILocalIdentity identity, IAdvancedPurchasingRepository repository)
{
    /// <summary>Saves supplier-product purchasing terms for an authorized owner or manager.</summary>
    public async Task<InventoryResult<SupplierProductTermsInfo>> SaveTermsAsync(string token, SupplierProductTermsDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (draft is null || draft.SupplierId == Guid.Empty || draft.ProductId == Guid.Empty || draft.ProductVersion <= 0 ||
            draft.ExpectedVersion < 0 || draft.UnitCostPerPurchaseUnit < 0 || draft.MinimumOrderQuantity <= 0 ||
            draft.LeadTimeDays is < 0 or > 365 || (!draft.Active && draft.Preferred) ||
            draft.SupplierSku is { Length: > 64 })
            return new(InventoryStatus.Invalid, null);
        try { return await repository.SaveTermsAsync(new(session.Installation.Scope.TenantId, session.UserId), draft, ct); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(InventoryStatus.Invalid, null); }
    }

    /// <summary>Lists supplier purchasing alternatives for the specified product within the authenticated tenant.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierProductTermsInfo>>> ListTermsAsync(string token, Guid productId, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        return new(InventoryStatus.Success, await repository.ListTermsAsync(session.Installation.Scope.TenantId, productId, ct));
    }

    /// <summary>Returns cost and preference history for a supplier-product relationship in the authenticated tenant.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierCostHistoryInfo>>> CostHistoryAsync(string token, Guid supplierId, Guid productId,
        int limit = 200, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (supplierId == Guid.Empty || productId == Guid.Empty || limit is < 1 or > 500) return new(InventoryStatus.Invalid, null);
        return new(InventoryStatus.Success, await repository.CostHistoryAsync(session.Installation.Scope.TenantId, supplierId, productId, limit, ct));
    }
}
