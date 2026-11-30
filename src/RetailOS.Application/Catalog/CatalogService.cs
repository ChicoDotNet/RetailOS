using RetailOS.Application.Identity;
using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

/// <summary>Derives tenant and actor from the validated local session; never takes scope from the UI.</summary>
public sealed class CatalogService(ILocalIdentity identity, ICatalogRepository repository)
{
    /// <summary>Creates a new department in the authorized tenant, rejecting duplicate names.</summary>
    public async Task<CatalogResult<DepartmentInfo>> CreateDepartmentAsync(string token, string name, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, null);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100) return new(CatalogStatus.Invalid, null);
        return await repository.CreateDepartmentAsync(Actor(session), name.Trim(), ct);
    }

    /// <summary>Lists the departments of the specified or authenticated tenant.</summary>
    public async Task<CatalogResult<IReadOnlyList<DepartmentInfo>>> ListDepartmentsAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ReadCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, null);
        return new(CatalogStatus.Success, await repository.ListDepartmentsAsync(session.Installation.Scope.TenantId, ct));
    }

    /// <summary>Creates or updates a product using its expected version, preserving catalog history.</summary>
    public async Task<CatalogResult<ProductEntry>> SaveAsync(string token, ProductDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, null);
        if (draft is null || draft.ExpectedVersion < 0 || (draft.Id is null ? draft.ExpectedVersion != 0 : draft.ExpectedVersion == 0))
            return new(CatalogStatus.Invalid, null);
        CatalogProduct product;
        try
        {
            product = CatalogProduct.Create(draft.Id ?? Guid.NewGuid(), draft.Sku, draft.Name, draft.DepartmentId,
                draft.Kind, draft.StockUnit, draft.PurchaseUnit, draft.SaleUnit, draft.Barcodes);
        }
        catch (ArgumentException) { return new(CatalogStatus.Invalid, null); }
        return await repository.SaveAsync(Actor(session), product, draft.ExpectedVersion, draft.Active, ct);
    }

    /// <summary>Searches the tenant catalog by name, SKU or barcode within the requested limit.</summary>
    public async Task<CatalogResult<IReadOnlyList<ProductEntry>>> SearchAsync(string token, string query, bool includeInactive = false, int limit = 100, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, includeInactive ? LocalPermission.ManageCatalog : LocalPermission.ReadCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, null);
        if (query is null || query.Length > 200 || limit is < 1 or > 500) return new(CatalogStatus.Invalid, null);
        return new(CatalogStatus.Success, await repository.SearchAsync(session.Installation.Scope.TenantId, query.Trim(), includeInactive, limit, ct));
    }

    private static CatalogActor Actor(AuthenticatedSession session) => new(session.Installation.Scope.TenantId, session.UserId);
}
