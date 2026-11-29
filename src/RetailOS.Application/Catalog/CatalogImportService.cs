using RetailOS.Application.Identity;

namespace RetailOS.Application.Catalog;

public sealed record ImportResult(CatalogStatus Status, int Created, IReadOnlyList<CsvIssue> Issues);

public interface ICatalogImportRepository
{
    Task<ImportResult> ImportNewAsync(CatalogActor actor, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
}
public sealed class CatalogImportService(ILocalIdentity identity, ICatalogImportRepository repository)
{
    public async Task<ImportResult> ImportNewAsync(string token, Guid priceListId, string csv, decimal minimumMargin, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, 0, []);
        if (priceListId == Guid.Empty || minimumMargin is < 0m or >= 1m) return new(CatalogStatus.Invalid, 0, [new(0, "Selecciona una lista y un margen mínimo entre 0 y menos de 100%.")]);
        var preview = CatalogCsv.Preview(csv);
        if (!preview.IsValid) return new(CatalogStatus.Invalid, 0, preview.Issues);
        return await repository.ImportNewAsync(new(session.Installation.Scope.TenantId, session.UserId), priceListId, preview, minimumMargin, ct);
    }
}
