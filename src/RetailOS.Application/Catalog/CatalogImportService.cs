using RetailOS.Application.Identity;

namespace RetailOS.Application.Catalog;

public sealed record ImportResult(CatalogStatus Status, int Created, IReadOnlyList<CsvIssue> Issues);

public interface ICatalogImportRepository
{
    Task<ImportResult> ImportNewAsync(CatalogActor actor, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
}
public sealed class CatalogImportService(ILocalIdentity identity, ICatalogImportRepository repository)
{
    public Task<ImportResult> ImportNewAsync(string token, Guid priceListId, string csv, decimal minimumMargin, CancellationToken ct = default)
        => throw new NotImplementedException("I08 RED");
}
