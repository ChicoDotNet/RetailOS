using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Pricing;
using RetailOS.Domain.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Persistence.Local.Inventory;
using RetailOS.Persistence.Local.Pricing;

namespace RetailOS.Persistence.Local.Catalog;

public sealed class LocalCatalogImport(LocalStore store) : ICatalogImportRepository
{
    private static string Fold(string value) => string.Concat(value.Trim().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        .Normalize(NormalizationForm.FormC).ToUpperInvariant();

    /// <inheritdoc/>
    public Task<ImportResult> ImportRetailAsync(CatalogActor actor, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default)
        => ImportCoreAsync(actor, null, preview, minimumMargin, ct);

    /// <inheritdoc/>
    public Task<ImportResult> ImportNewAsync(CatalogActor actor, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default)
        => ImportCoreAsync(actor, priceListId, preview, minimumMargin, ct);

    /// <inheritdoc/>
    public Task<ImportResult> ImportNewWithOpeningAsync(CatalogActor actor, BranchScope scope, Guid priceListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct = default)
    {
        if (scope.TenantId != actor.TenantId || scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty || !preview.IsValid)
            return Task.FromResult(new ImportResult(CatalogStatus.Invalid, 0, [new(0, "Sucursal o existencias inválidas.")]));
        return ImportCoreAsync(actor, priceListId, preview, minimumMargin, ct, scope);
    }

    /// <inheritdoc/>
    public Task<ImportResult> ImportRetailOpeningAsync(CatalogActor actor, BranchScope scope, CsvPreview preview, decimal quantity, decimal minimumMargin, CancellationToken ct = default)
    {
        if (scope.TenantId != actor.TenantId || scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty ||
            !preview.IsValid || preview.Rows.Count != 1 || quantity <= 0 ||
            (preview.Rows[0].Unit == "pza" && decimal.Truncate(quantity) != quantity))
            return Task.FromResult(new ImportResult(CatalogStatus.Invalid, 0, [new(0, "Existencia inicial inválida.")]));
        return ImportCoreAsync(actor, null, preview, minimumMargin, ct, scope, quantity);
    }

    private async Task<ImportResult> ImportCoreAsync(CatalogActor actor, Guid? selectedListId, CsvPreview preview, decimal minimumMargin, CancellationToken ct, BranchScope? openingScope = null, decimal openingQuantity = 0m)
    {
        if (!preview.IsValid) return new(CatalogStatus.Invalid, 0, preview.Issues);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var tenant = actor.TenantId;
        Guid priceListId;
        if (selectedListId is Guid selected)
        {
            if (!await db.PriceLists.AnyAsync(x => x.TenantId == tenant && x.Id == selected, ct))
                return new(CatalogStatus.NotFound, 0, [new(0, "La lista de precios ya no existe.")]);
            priceListId = selected;
        }
        else
        {
            var retail = await db.PriceLists.SingleOrDefaultAsync(x => x.TenantId == tenant && x.NormalizedName == "MENUDEO", ct);
            if (retail is null)
            {
                retail = new PriceListRow { TenantId = tenant, Id = Guid.NewGuid(), Name = "Menudeo", NormalizedName = "MENUDEO" };
                db.PriceLists.Add(retail);
            }
            priceListId = retail.Id;
        }
        var departments = (await db.CatalogDepartments.Where(x => x.TenantId == tenant).ToListAsync(ct))
            .ToDictionary(x => x.NormalizedName, StringComparer.Ordinal);
        var proposed = preview.Rows.SelectMany(x => new[] { x.Sku, x.Barcode }).OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var batch in proposed.Chunk(500))
        {
            var matches = await db.CatalogCodes.AsNoTracking().Where(x => x.TenantId == tenant && batch.Contains(x.Code))
                .Select(x => x.Code).ToListAsync(ct);
            existing.UnionWith(matches);
        }
        var conflicts = preview.Rows.Where(x => existing.Contains(x.Sku) || (x.Barcode is not null && existing.Contains(x.Barcode)))
            .Select(x => new CsvIssue(x.Row, "SKU o código ya registrado. No se importó ningún producto.")).ToArray();
        if (conflicts.Length > 0) return new(CatalogStatus.Duplicate, 0, conflicts);
        var masterIds = preview.Rows.Select(x => x.MasterTemplateId).OfType<string>().ToArray();
        var legacySkus = masterIds.Select(x => x.ToUpperInvariant()).ToArray();
        if (masterIds.Distinct(StringComparer.Ordinal).Count() != masterIds.Length ||
            await db.CatalogProducts.AnyAsync(x => x.TenantId == tenant && ((x.MasterTemplateId != null && masterIds.Contains(x.MasterTemplateId)) || legacySkus.Contains(x.Sku)), ct))
            return new(CatalogStatus.Duplicate, 0, [new(0, "La plantilla maestra ya tiene un producto vinculado. No se importó ningún producto.")]);
        var now = DateTimeOffset.UtcNow;
        WarehouseRow? openingWarehouse = null;
        if (openingScope is { } branch)
            openingWarehouse = await LocalInventoryPurchasing.EnsureWarehouseAsync(db, branch.TenantId, branch.BranchId, ct);
        foreach (var row in preview.Rows)
        {
            ct.ThrowIfCancellationRequested();
            var departmentKey = Fold(row.Department);
            if (string.IsNullOrEmpty(departmentKey)) return new(CatalogStatus.Invalid, 0, [new(row.Row, "Departamento inválido.")]);
            if (!departments.TryGetValue(departmentKey, out var department))
            {
                department = new CatalogDepartmentRow { TenantId = tenant, Id = Guid.NewGuid(), Name = row.Department, NormalizedName = departmentKey };
                db.CatalogDepartments.Add(department);
                departments.Add(departmentKey, department);
            }
            var dimension = row.Unit switch
            {
                "kg" => QuantityDimension.Mass, "l" => QuantityDimension.Volume,
                "m" => QuantityDimension.Length, _ => QuantityDimension.Piece
            };
            var unit = UnitOfMeasure.Create(row.Unit, dimension, 1m);
            var barcodes = row.Barcode is null ? Array.Empty<string>() : new[] { row.Barcode };
            var product = CatalogProduct.Create(Guid.NewGuid(), row.Sku, row.Name, department.Id, ProductKind.Stocked, unit, unit, unit, barcodes);
            db.CatalogProducts.Add(new CatalogProductRow
            {
                TenantId = tenant, Id = product.Id, DepartmentId = department.Id, Sku = product.Sku,
                Name = product.Name, MasterTemplateId = row.MasterTemplateId, NameSearch = Fold(product.Name), Kind = (int)product.Kind, Dimension = (int)dimension,
                StockSymbol = row.Unit, StockFactor = 1m, PurchaseSymbol = row.Unit, PurchaseFactor = 1m,
                SaleSymbol = row.Unit, SaleFactor = 1m, Version = 1, Active = true
            });
            foreach (var code in product.Barcodes.Append(product.Sku).Distinct(StringComparer.Ordinal))
                db.CatalogCodes.Add(new CatalogCodeRow { TenantId = tenant, ProductId = product.Id, Code = code, IsBarcode = product.Barcodes.Contains(code, StringComparer.Ordinal) });
            db.CatalogHistory.Add(new CatalogHistoryRow
            {
                TenantId = tenant, ProductId = product.Id, Version = 1, ActorId = actor.UserId,
                AtUtc = now, Snapshot = JsonSerializer.Serialize(new ProductEntry(product, 1, true, row.MasterTemplateId))
            });
            var quantity = row.OpeningQuantity ?? openingQuantity;
            if (openingScope is { } scope && openingWarehouse is { } warehouse && quantity > 0m)
            {
                var movement = StockMovement.Create(Guid.NewGuid(), product.Id, InventoryMovementKind.Opening,
                    quantity, row.Cost, null, "Inventario inicial · alta de catálogo", actor.UserId, now);
                var status = await LocalInventoryPurchasing.ApplyStockAsync(db, scope, warehouse.Id, movement, ct);
                if (status != RetailOS.Application.Inventory.InventoryStatus.Success)
                    return new(CatalogStatus.Invalid, 0, [new(row.Row, "No se pudo registrar la existencia inicial.")]);
                LocalInventoryPurchasing.AddMovementEvents(db, scope, warehouse.Id, movement);
            }
            db.PriceRules.Add(new PriceRuleRow
            {
                TenantId = tenant, Id = Guid.NewGuid(), ProductId = product.Id, ProductVersion = 1,
                ListId = priceListId, Version = 1, Cost = row.Cost, Method = (int)PriceMethod.Fixed,
                Value = row.SalePrice, Increment = .01m, MinimumMargin = minimumMargin, MinimumQuantity = 0m,
                ValidFrom = now, ActorId = actor.UserId, CreatedAt = now
            });
            if (row.WholesalePrice is decimal bulk && row.WholesaleMinimumQuantity is decimal minimum)
                db.PriceRules.Add(new PriceRuleRow
                {
                    TenantId = tenant, Id = Guid.NewGuid(), ProductId = product.Id, ProductVersion = 1,
                    ListId = priceListId, Version = 1, Cost = row.Cost, Method = (int)PriceMethod.Fixed,
                    Value = bulk, Increment = .01m, MinimumMargin = minimumMargin, MinimumQuantity = minimum,
                    ValidFrom = now, ActorId = actor.UserId, CreatedAt = now
                });
        }
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 })
        { return new(CatalogStatus.Duplicate, 0, [new(0, "Colisión concurrente. Se canceló el lote completo.")]); }
        return new(CatalogStatus.Success, preview.Rows.Count, []);
    }
}
