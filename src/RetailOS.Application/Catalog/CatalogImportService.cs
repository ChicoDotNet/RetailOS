using RetailOS.Application.Identity;
using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

public sealed record QuickProductDraft(string Code, string Name, string Department, string Unit, decimal Cost, decimal SalePrice, bool CodeIsBarcode = true);

public sealed record ImportResult(CatalogStatus Status, int Created, IReadOnlyList<CsvIssue> Issues);

public interface ICatalogImportRepository
{
    Task<ImportResult> ImportRetailAsync(CatalogActor actor, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
    Task<ImportResult> ImportNewAsync(CatalogActor actor, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
}
public sealed class CatalogImportService(ILocalIdentity identity, ICatalogImportRepository repository)
{
    public async Task<ImportResult> CreateQuickAsync(string token, QuickProductDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, 0, []);
        if (draft is null || string.IsNullOrWhiteSpace(draft.Name) || draft.Name.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(draft.Department) || draft.Department.Trim().Length > 100 ||
            draft.Unit is not ("pza" or "kg" or "l" or "m") || draft.Cost < 0 ||
            draft.SalePrice <= 0 || decimal.Round(draft.SalePrice, 2) != draft.SalePrice)
            return new(CatalogStatus.Invalid, 0, [new(1, "Revisa código, nombre, departamento, unidad, costo y precio positivo.")]);
        string code;
        try { code = CatalogProduct.NormalizeCode(draft.Code); }
        catch (ArgumentException) { return new(CatalogStatus.Invalid, 0, [new(1, "Código inválido.")]); }
        var row = new CsvProductRow(1, code, draft.Name.Trim(), draft.Department.Trim(), draft.Unit, draft.CodeIsBarcode ? code : null, draft.Cost, draft.SalePrice);
        return await repository.ImportRetailAsync(new(session.Installation.Scope.TenantId, session.UserId), new([row], []), .30m, ct);
    }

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
