using RetailOS.Application.Identity;
using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

public sealed class CatalogService(ILocalIdentity identity, ICatalogRepository repository)
{
    public Task<CatalogResult<DepartmentInfo>> CreateDepartmentAsync(string token, string name, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
    public Task<CatalogResult<IReadOnlyList<DepartmentInfo>>> ListDepartmentsAsync(string token, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
    public Task<CatalogResult<ProductEntry>> SaveAsync(string token, ProductDraft draft, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
    public Task<CatalogResult<IReadOnlyList<ProductEntry>>> SearchAsync(string token, string query, bool includeInactive = false, int limit = 100, CancellationToken ct = default) => throw new NotImplementedException("I07 RED");
}
