using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

public sealed record CatalogActor(Guid TenantId, Guid UserId);
public sealed record DepartmentInfo(Guid Id, string Name);
public sealed record ProductDraft(Guid? Id, int ExpectedVersion, string Sku, string Name, Guid DepartmentId,
    ProductKind Kind, UnitOfMeasure StockUnit, UnitOfMeasure PurchaseUnit, UnitOfMeasure SaleUnit,
    IReadOnlyList<string> Barcodes, bool Active = true);
public sealed record ProductEntry(CatalogProduct Product, int Version, bool Active);
public enum CatalogStatus { Success, Denied, Duplicate, NotFound, VersionConflict, Invalid }
public sealed record CatalogResult<T>(CatalogStatus Status, T? Value) where T : class;

public interface ICatalogRepository
{
    Task<CatalogResult<DepartmentInfo>> CreateDepartmentAsync(CatalogActor actor, string name, CancellationToken ct = default);
    Task<IReadOnlyList<DepartmentInfo>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default);
    Task<CatalogResult<ProductEntry>> SaveAsync(CatalogActor actor, CatalogProduct product, int expectedVersion, bool active, CancellationToken ct = default);
    Task<IReadOnlyList<ProductEntry>> SearchAsync(Guid tenantId, string query, bool includeInactive, int limit, CancellationToken ct = default);
}
