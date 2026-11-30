using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;

namespace RetailOS.Persistence.Local.Inventory;

public sealed class LocalAdvancedPurchasing(LocalStore store) : IAdvancedPurchasingRepository
{
    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierProductTermsInfo>> SaveTermsAsync(CatalogActor actor, SupplierProductTermsDraft draft, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == actor.TenantId && x.Id == draft.SupplierId && x.Active, ct);
        if (supplier is null) return new(InventoryStatus.NotFound, null);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == actor.TenantId && x.Id == draft.ProductId && x.Active, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        if (product.Version != draft.ProductVersion) return new(InventoryStatus.VersionConflict, null);

        var sku = string.IsNullOrWhiteSpace(draft.SupplierSku) ? null : draft.SupplierSku.Trim();
        if (sku is { Length: > 64 } || (sku is not null && sku.Any(char.IsControl)))
            return new(InventoryStatus.Invalid, null);

        var row = await db.SupplierProductTerms.SingleOrDefaultAsync(x => x.TenantId == actor.TenantId &&
            x.SupplierId == draft.SupplierId && x.ProductId == draft.ProductId, ct);
        if (row is null)
        {
            if (draft.ExpectedVersion != 0) return new(InventoryStatus.VersionConflict, null);
        }
        else if (row.Version != draft.ExpectedVersion) return new(InventoryStatus.VersionConflict, Info(row, supplier.Name));

        var now = DateTimeOffset.UtcNow;
        if (draft.Preferred)
        {
            var previous = await db.SupplierProductTerms.Where(x => x.TenantId == actor.TenantId &&
                x.ProductId == draft.ProductId && x.SupplierId != draft.SupplierId && x.Active && x.Preferred).ToListAsync(ct);
            foreach (var other in previous)
            {
                other.Preferred = false;
                other.Version = checked(other.Version + 1);
                other.UpdatedBy = actor.UserId;
                other.UpdatedAtUtc = now;
                AddHistory(db, other, actor.UserId, now);
            }
            // Flush the demotion first so SQLite's partial unique index never observes two active preferred rows.
            // The surrounding transaction still rolls the demotion back if the target write fails.
            if (previous.Count > 0) await db.SaveChangesAsync(ct);
        }

        if (row is null)
        {
            row = new SupplierProductTermsRow
            {
                TenantId = actor.TenantId, SupplierId = draft.SupplierId, ProductId = draft.ProductId,
                ProductVersion = draft.ProductVersion, SupplierSku = sku,
                UnitCostPerPurchaseUnit = draft.UnitCostPerPurchaseUnit,
                MinimumOrderQuantity = draft.MinimumOrderQuantity, LeadTimeDays = draft.LeadTimeDays,
                Preferred = draft.Preferred, Active = draft.Active, Version = 1,
                UpdatedBy = actor.UserId, UpdatedAtUtc = now
            };
            db.SupplierProductTerms.Add(row);
        }
        else
        {
            row.ProductVersion = draft.ProductVersion;
            row.SupplierSku = sku;
            row.UnitCostPerPurchaseUnit = draft.UnitCostPerPurchaseUnit;
            row.MinimumOrderQuantity = draft.MinimumOrderQuantity;
            row.LeadTimeDays = draft.LeadTimeDays;
            row.Preferred = draft.Preferred;
            row.Active = draft.Active;
            row.Version = checked(row.Version + 1);
            row.UpdatedBy = actor.UserId;
            row.UpdatedAtUtc = now;
        }
        AddHistory(db, row, actor.UserId, now);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException) { return new(InventoryStatus.VersionConflict, null); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row, supplier.Name));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierProductTermsInfo>> ListTermsAsync(Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var rows = await (from terms in db.SupplierProductTerms.AsNoTracking()
                          join supplier in db.Suppliers.AsNoTracking()
                              on new { terms.TenantId, Id = terms.SupplierId } equals new { supplier.TenantId, supplier.Id }
                          where terms.TenantId == tenantId && terms.ProductId == productId
                          select new { Terms = terms, Supplier = supplier.Name }).ToListAsync(ct);
        return rows.OrderByDescending(x => x.Terms.Active && x.Terms.Preferred)
            .ThenByDescending(x => x.Terms.Active)
            .ThenBy(x => x.Terms.UnitCostPerPurchaseUnit)
            .ThenBy(x => x.Terms.LeadTimeDays)
            .ThenBy(x => x.Supplier, StringComparer.Ordinal)
            .Select(x => Info(x.Terms, x.Supplier)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierCostHistoryInfo>> CostHistoryAsync(Guid tenantId, Guid supplierId, Guid productId, int limit, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var rows = await db.SupplierCostHistory.AsNoTracking().Where(x => x.TenantId == tenantId &&
            x.SupplierId == supplierId && x.ProductId == productId).ToListAsync(ct);
        return rows.OrderByDescending(x => x.ChangedAtUtc).ThenByDescending(x => x.Sequence).Take(limit)
            .Select(x => new SupplierCostHistoryInfo(x.SupplierId, x.ProductId, x.TermsVersion,
                x.UnitCostPerPurchaseUnit, x.MinimumOrderQuantity, x.LeadTimeDays, x.Preferred,
                x.ActorId, x.ChangedAtUtc)).ToArray();
    }

    private static SupplierProductTermsInfo Info(SupplierProductTermsRow x, string supplierName) =>
        new(x.SupplierId, supplierName, x.ProductId, x.ProductVersion, x.SupplierSku,
            x.UnitCostPerPurchaseUnit, x.MinimumOrderQuantity, x.LeadTimeDays, x.Preferred,
            x.Active, x.Version, x.UpdatedAtUtc);

    private static void AddHistory(LocalDbContext db, SupplierProductTermsRow row, Guid actor, DateTimeOffset now) =>
        db.SupplierCostHistory.Add(new SupplierCostHistoryRow
        {
            TenantId = row.TenantId, SupplierId = row.SupplierId, ProductId = row.ProductId,
            TermsVersion = row.Version, UnitCostPerPurchaseUnit = row.UnitCostPerPurchaseUnit,
            MinimumOrderQuantity = row.MinimumOrderQuantity, LeadTimeDays = row.LeadTimeDays,
            Preferred = row.Preferred, ActorId = actor, ChangedAtUtc = now
        });
}
