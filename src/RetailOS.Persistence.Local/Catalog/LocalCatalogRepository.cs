using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Domain.Catalog;

namespace RetailOS.Persistence.Local.Catalog;

public sealed class LocalCatalogRepository(LocalStore store, TimeProvider? clock = null) : ICatalogRepository
{
    private readonly TimeProvider time = clock ?? TimeProvider.System;

    private static string Fold(string value)
    {
        var normalized = value.Trim().Normalize(NormalizationForm.FormD);
        return string.Concat(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    private static bool IsUniqueConflict(DbUpdateException ex) =>
        ex.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 };

    /// <inheritdoc/>
    public async Task<CatalogResult<DepartmentInfo>> CreateDepartmentAsync(CatalogActor actor, string name, CancellationToken ct = default)
    {
        var normalized = Fold(name);
        if (string.IsNullOrWhiteSpace(normalized)) return new(CatalogStatus.Invalid, null);
        await using var db = store.CreateContext();
        var row = new CatalogDepartmentRow { TenantId = actor.TenantId, Id = Guid.NewGuid(), Name = name, NormalizedName = normalized };
        db.CatalogDepartments.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueConflict(ex)) { return new(CatalogStatus.Duplicate, null); }
        return new(CatalogStatus.Success, new(row.Id, row.Name));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DepartmentInfo>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        return await db.CatalogDepartments.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.NormalizedName).Select(x => new DepartmentInfo(x.Id, x.Name)).ToListAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<CatalogResult<ProductEntry>> SaveAsync(CatalogActor actor, CatalogProduct product, int expectedVersion, bool active, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var tenant = actor.TenantId;
        if (!await db.CatalogDepartments.AnyAsync(x => x.TenantId == tenant && x.Id == product.DepartmentId, ct))
            return new(CatalogStatus.NotFound, null);

        var row = await db.CatalogProducts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == product.Id, ct);
        if (expectedVersion == 0 && row is not null) return new(CatalogStatus.VersionConflict, null);
        if (expectedVersion > 0 && row is null) return new(CatalogStatus.NotFound, null);
        if (row is not null && row.Version != expectedVersion) return new(CatalogStatus.VersionConflict, null);

        var codes = product.Barcodes.Append(product.Sku).Distinct(StringComparer.Ordinal).ToArray();
        if (await db.CatalogCodes.AnyAsync(x => x.TenantId == tenant && x.ProductId != product.Id && codes.Contains(x.Code), ct))
            return new(CatalogStatus.Duplicate, null);

        if (row is null)
        {
            row = new CatalogProductRow { TenantId = tenant, Id = product.Id };
            db.CatalogProducts.Add(row);
        }
        row.DepartmentId = product.DepartmentId;
        row.Sku = product.Sku; row.Name = product.Name; row.NameSearch = Fold(product.Name);
        row.Kind = (int)product.Kind; row.Dimension = (int)product.StockUnit.Dimension;
        row.StockSymbol = product.StockUnit.Symbol; row.StockFactor = product.StockUnit.FactorToBase;
        row.PurchaseSymbol = product.PurchaseUnit.Symbol; row.PurchaseFactor = product.PurchaseUnit.FactorToBase;
        row.SaleSymbol = product.SaleUnit.Symbol; row.SaleFactor = product.SaleUnit.FactorToBase;
        row.Version = checked(expectedVersion + 1); row.Active = active;

        var previous = await db.CatalogCodes.Where(x => x.TenantId == tenant && x.ProductId == product.Id).ToListAsync(ct);
        foreach (var existing in previous)
        {
            if (!codes.Contains(existing.Code, StringComparer.Ordinal)) db.CatalogCodes.Remove(existing);
            else existing.IsBarcode = product.Barcodes.Contains(existing.Code, StringComparer.Ordinal);
        }
        foreach (var code in codes.Except(previous.Select(x => x.Code), StringComparer.Ordinal))
            db.CatalogCodes.Add(new CatalogCodeRow { TenantId = tenant, ProductId = product.Id, Code = code, IsBarcode = product.Barcodes.Contains(code, StringComparer.Ordinal) });

        var entry = new ProductEntry(product, row.Version, active, row.MasterTemplateId);
        db.CatalogHistory.Add(new CatalogHistoryRow
        {
            TenantId = tenant, ProductId = product.Id, Version = row.Version, ActorId = actor.UserId,
            AtUtc = time.GetUtcNow(), Snapshot = JsonSerializer.Serialize(entry)
        });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueConflict(ex)) { return new(CatalogStatus.Duplicate, null); }
        return new(CatalogStatus.Success, entry);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ProductEntry>> SearchAsync(Guid tenantId, string query, bool includeInactive, int limit, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var folded = Fold(query);
        var code = query.Trim().ToUpperInvariant();
        var masterQuery = query.Trim().ToLowerInvariant();
        var items = db.CatalogProducts.AsNoTracking().Where(x => x.TenantId == tenantId && (includeInactive || x.Active));
        if (code.Length != 0)
            items = items.Where(x => x.NameSearch.Contains(folded) || x.Sku.Contains(code) || (x.MasterTemplateId != null && x.MasterTemplateId.Contains(masterQuery)) ||
                db.CatalogCodes.Any(c => c.TenantId == tenantId && c.ProductId == x.Id && c.Code == code));
        var rows = await items.OrderByDescending(x => x.MasterTemplateId == masterQuery || x.Sku == code ||
                db.CatalogCodes.Any(c => c.TenantId == tenantId && c.ProductId == x.Id && c.Code == code))
            .ThenBy(x => x.NameSearch).ThenBy(x => x.Sku).Take(limit).ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToArray();
        var allCodes = await db.CatalogCodes.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsBarcode && ids.Contains(x.ProductId))
            .OrderBy(x => x.Code).ToListAsync(ct);
        var lookup = allCodes.ToLookup(x => x.ProductId, x => x.Code);
        return rows.Select(x =>
        {
            var dim = (QuantityDimension)x.Dimension;
            var product = CatalogProduct.Create(x.Id, x.Sku, x.Name, x.DepartmentId, (ProductKind)x.Kind,
                UnitOfMeasure.Create(x.StockSymbol, dim, x.StockFactor), UnitOfMeasure.Create(x.PurchaseSymbol, dim, x.PurchaseFactor),
                UnitOfMeasure.Create(x.SaleSymbol, dim, x.SaleFactor), lookup[x.Id]);
            return new ProductEntry(product, x.Version, x.Active, x.MasterTemplateId);
        }).ToArray();
    }
}
