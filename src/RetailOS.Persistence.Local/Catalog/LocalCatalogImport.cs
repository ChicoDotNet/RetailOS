using RetailOS.Application.Catalog;

namespace RetailOS.Persistence.Local.Catalog;

public sealed class LocalCatalogImport(LocalStore store) : ICatalogImportRepository
{
    public Task<ImportResult> ImportNewAsync(CatalogActor actor, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default)
        => throw new NotImplementedException("I08 RED");
}
