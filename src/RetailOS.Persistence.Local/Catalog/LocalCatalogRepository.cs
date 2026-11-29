using RetailOS.Application.Catalog;
using RetailOS.Domain.Catalog;

namespace RetailOS.Persistence.Local.Catalog;

public sealed class LocalCatalogRepository(LocalStore store, TimeProvider? clock = null) : ICatalogRepository
{
    public Task<CatalogResult<DepartmentInfo>> CreateDepartmentAsync(CatalogActor actor, string name, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
    public Task<IReadOnlyList<DepartmentInfo>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
    public Task<CatalogResult<ProductEntry>> SaveAsync(CatalogActor actor, CatalogProduct product, int expectedVersion, bool active, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
    public Task<IReadOnlyList<ProductEntry>> SearchAsync(Guid tenantId, string query, bool includeInactive, int limit, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
}
