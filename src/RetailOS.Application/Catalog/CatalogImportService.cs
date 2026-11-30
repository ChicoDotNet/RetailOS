using RetailOS.Application.Identity;
using RetailOS.Domain.Catalog;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Plugins;
using RetailOS.Application.Plugins;

namespace RetailOS.Application.Catalog;

public sealed record QuickProductDraft(string Code, string Name, string Department, string Unit, decimal Cost, decimal SalePrice, bool CodeIsBarcode = true, decimal? OpeningQuantity = null, decimal? WholesalePrice = null, decimal? WholesaleMinimumQuantity = null, string? MasterTemplateId = null);

public sealed record ImportResult(CatalogStatus Status, int Created, IReadOnlyList<CsvIssue> Issues);

public interface ICatalogImportRepository
{
    /// <summary>Creates new retail products and prices without replacing existing codes.</summary>
    Task<ImportResult> ImportRetailAsync(CatalogActor actor, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
    /// <summary>Creates new retail products in the selected price list.</summary>
    Task<ImportResult> ImportNewAsync(CatalogActor actor, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
    /// <summary>Imports new products with optional opening quantities in the authenticated branch, atomically.</summary>
    Task<ImportResult> ImportNewWithOpeningAsync(CatalogActor actor, BranchScope scope, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default);
    /// <summary>Creates a single product, its retail price and positive opening stock atomically in the authenticated branch.</summary>
    Task<ImportResult> ImportRetailOpeningAsync(CatalogActor actor, BranchScope scope, CsvPreview preview, decimal quantity, decimal minimumMargin, CancellationToken ct = default);
}
public sealed class CatalogImportService(ILocalIdentity identity, ICatalogImportRepository repository, IIndustryCatalogSource? source = null, IIndustryRepository? industries = null)
{
    /// <summary>Validates and creates a new product with its retail price and optional opening stock; existing products are never overwritten.</summary>
    public async Task<ImportResult> CreateQuickAsync(string token, QuickProductDraft draft, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, 0, []);
        if (draft is null || string.IsNullOrWhiteSpace(draft.Name) || draft.Name.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(draft.Department) || draft.Department.Trim().Length > 100 ||
            draft.Unit is not ("pza" or "kg" or "l" or "m") || draft.Cost < 0 ||
            draft.OpeningQuantity is < 0m ||
            (draft.Unit == "pza" && draft.OpeningQuantity is decimal pieces && decimal.Truncate(pieces) != pieces) ||
            draft.SalePrice <= 0 || decimal.Round(draft.SalePrice, 2) != draft.SalePrice)
            return new(CatalogStatus.Invalid, 0, [new(1, "Revisa código, nombre, departamento, unidad, costo, precio positivo y existencia inicial válida.")]);
        if (draft.WholesalePrice.HasValue != draft.WholesaleMinimumQuantity.HasValue ||
            (draft.WholesalePrice is decimal bulk && (bulk <= 0 || bulk > draft.SalePrice || decimal.Round(bulk, 2) != bulk)) ||
            (draft.WholesaleMinimumQuantity is decimal minimum && (minimum <= 0 || (draft.Unit == "pza" && decimal.Truncate(minimum) != minimum))))
            return new(CatalogStatus.Invalid, 0, [new(1, "Mayoreo requiere precio positivo no superior al menudeo y cantidad mínima válida.")]);
        if (draft.MasterTemplateId is { } master && !(await TemplatesAsync(session.Installation.Scope, ct)).Any(x => x.Id == master && x.Unit == draft.Unit))
            return new(CatalogStatus.Invalid, 0, [new(1, "Plantilla maestra o unidad incompatible.")]);
        string code;
        try { code = CatalogProduct.NormalizeCode(draft.Code); }
        catch (ArgumentException) { return new(CatalogStatus.Invalid, 0, [new(1, "Código inválido.")]); }
        var row = new CsvProductRow(1, code, draft.Name.Trim(), draft.Department.Trim(), draft.Unit, draft.CodeIsBarcode ? code : null, draft.Cost, draft.SalePrice, draft.WholesalePrice, draft.WholesaleMinimumQuantity, draft.MasterTemplateId);
        var actor = new CatalogActor(session.Installation.Scope.TenantId, session.UserId);
        if (draft.OpeningQuantity is > 0m)
        {
            var stockSession = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
            if (stockSession is null || stockSession.Installation.Scope != session.Installation.Scope || stockSession.UserId != session.UserId)
                return new(CatalogStatus.Denied, 0, []);
            return await repository.ImportRetailOpeningAsync(actor, session.Installation.Scope, new([row], []), draft.OpeningQuantity.Value, .30m, ct);
        }
        return await repository.ImportRetailAsync(actor, new([row], []), .30m, ct);
    }

    /// <summary>Validates CSV and imports new products and prices into an authorized tenant's price list.</summary>
    public async Task<ImportResult> ImportNewAsync(string token, Guid priceListId, string csv, decimal minimumMargin, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, 0, []);
        if (priceListId == Guid.Empty || minimumMargin is < 0m or >= 1m) return new(CatalogStatus.Invalid, 0, [new(0, "Selecciona una lista y un margen mínimo entre 0 y menos de 100%.")]);
        var preview = CatalogCsv.Preview(csv, await TemplatesAsync(session.Installation.Scope, ct));
        if (!preview.IsValid) return new(CatalogStatus.Invalid, 0, preview.Issues);
        var actor = new CatalogActor(session.Installation.Scope.TenantId, session.UserId);
        if (preview.Rows.Any(x => x.OpeningQuantity is > 0m))
        {
            var stockSession = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
            if (stockSession is null || stockSession.Installation.Scope != session.Installation.Scope || stockSession.UserId != session.UserId)
                return new(CatalogStatus.Denied, 0, []);
            return await repository.ImportNewWithOpeningAsync(actor, session.Installation.Scope, priceListId, preview, minimumMargin, ct);
        }
        return await repository.ImportNewAsync(actor, priceListId, preview, minimumMargin, ct);
    }

    /// <summary>Previews CSV using the authenticated branch's trusted master catalog; does not write commercial data.</summary>
    public async Task<CsvPreview> PreviewAsync(string token, string csv, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new([], [new(0, "Sin autorización.")]);
        return CatalogCsv.Preview(csv, await TemplatesAsync(session.Installation.Scope, ct));
    }

    private async Task<IReadOnlyList<MasterProductTemplate>> TemplatesAsync(BranchScope scope, CancellationToken ct)
    {
        // Existing headless consumers use the embedded global registry; desktop explicitly supplies branch selections.
        var ids = industries is null ? MexicanIndustryCatalog.Modules.Select(x => x.Id).ToArray()
            : await industries.ReadAsync(scope, ct);
        return IndustryCatalogSnapshot.Resolve(source ?? new EmbeddedIndustryCatalogSource(), ids).Products;
    }
}
