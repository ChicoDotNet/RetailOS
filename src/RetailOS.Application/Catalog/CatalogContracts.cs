using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

public sealed record CatalogActor(Guid TenantId, Guid UserId);
public sealed record DepartmentInfo(Guid Id, string Name);
public sealed record ProductDraft(Guid? Id, int ExpectedVersion, string Sku, string Name, Guid DepartmentId,
    ProductKind Kind, UnitOfMeasure StockUnit, UnitOfMeasure PurchaseUnit, UnitOfMeasure SaleUnit,
    IReadOnlyList<string> Barcodes, bool Active = true);
public sealed record ProductEntry(CatalogProduct Product, int Version, bool Active, string? MasterTemplateId = null);
public enum CatalogStatus { Success, Denied, Duplicate, NotFound, VersionConflict, Invalid }
public sealed record CatalogResult<T>(CatalogStatus Status, T? Value) where T : class;

public interface ICatalogRepository
{
    /// <summary>Creates a new department in the authorized tenant, rejecting duplicate names.</summary>
    Task<CatalogResult<DepartmentInfo>> CreateDepartmentAsync(CatalogActor actor, string name, CancellationToken ct = default);
    /// <summary>Lists the departments of the specified or authenticated tenant.</summary>
    Task<IReadOnlyList<DepartmentInfo>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default);
    /// <summary>Creates or updates a product using its expected version, preserving catalog history.</summary>
    Task<CatalogResult<ProductEntry>> SaveAsync(CatalogActor actor, CatalogProduct product, int expectedVersion, bool active, CancellationToken ct = default);
    /// <summary>Searches the tenant catalog by name, SKU or barcode within the requested limit.</summary>
    Task<IReadOnlyList<ProductEntry>> SearchAsync(Guid tenantId, string query, bool includeInactive, int limit, CancellationToken ct = default);
}
