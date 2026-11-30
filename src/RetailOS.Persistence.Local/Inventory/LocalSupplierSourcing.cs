using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Purchasing;

namespace RetailOS.Persistence.Local.Inventory;

/// <summary>Branch-local, immutable supplier quotation catalog. Offers never modify stock or prices.</summary>
public sealed class LocalSupplierSourcing(LocalStore store) : ISupplierSourcingRepository
{
    private static IQueryable<SupplierOfferRow> Scoped(LocalDbContext db, BranchScope scope) =>
        db.Set<SupplierOfferRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);
    private static SupplierOfferInfo Info(SupplierOfferRow r, string name) =>
        new(r.Id, r.ProductId, r.ProductVersion, r.SupplierId, name, r.Reference, r.UnitCost, r.MinimumQuantity,
            r.ValidFrom, r.ValidUntil, r.LeadDays, r.PurchaseUnit, r.PurchaseFactorToStock, r.WithdrawalReason, r.WithdrawnBy, r.WithdrawnAtUtc);

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierOfferInfo>> RecordAsync(CatalogActor actor, BranchScope scope, SupplierOfferDraft draft, CancellationToken ct)
    {
        if (actor.TenantId != scope.TenantId || actor.UserId == Guid.Empty || scope.TenantId == Guid.Empty ||
            scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var prior = await Scoped(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.Id, ct);
        if (prior is not null)
        {
            if (prior.RecordedBy != actor.UserId || prior.ProductId != draft.ProductId || prior.ProductVersion != draft.ProductVersion ||
                prior.SupplierId != draft.SupplierId || prior.Reference != draft.Reference || prior.UnitCost != draft.UnitCost ||
                prior.MinimumQuantity != draft.MinimumQuantity || prior.ValidFrom != draft.ValidFrom ||
                prior.ValidUntil != draft.ValidUntil || prior.LeadDays != draft.LeadDays) return new(InventoryStatus.Conflict, null);
            var name = await db.Suppliers.Where(x => x.TenantId == scope.TenantId && x.Id == prior.SupplierId).Select(x => x.Name).SingleAsync(ct);
            return new(InventoryStatus.AlreadyRecorded, Info(prior, name));
        }
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == draft.ProductId && x.Active, ct);
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == draft.SupplierId && x.Active, ct);
        if (product is null || supplier is null) return new(InventoryStatus.NotFound, null);
        if (product.Version != draft.ProductVersion) return new(InventoryStatus.VersionConflict, null);
        if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
        if (await Scoped(db, scope).AnyAsync(x => x.ProductId == draft.ProductId && x.SupplierId == draft.SupplierId && x.Reference == draft.Reference, ct))
            return new(InventoryStatus.Conflict, null);
        var factor = product.PurchaseFactor / product.StockFactor;
        if (factor <= 0m) return new(InventoryStatus.Invalid, null);
        _ = checked(draft.UnitCost / factor);
        var row = new SupplierOfferRow { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = draft.Id,
            ProductId = draft.ProductId, ProductVersion = draft.ProductVersion, SupplierId = draft.SupplierId,
            Reference = draft.Reference, UnitCost = draft.UnitCost, MinimumQuantity = draft.MinimumQuantity,
            ValidFrom = draft.ValidFrom, ValidUntil = draft.ValidUntil, LeadDays = draft.LeadDays,
            PurchaseUnit = product.PurchaseSymbol, PurchaseFactorToStock = factor, RecordedBy = actor.UserId, RecordedAtUtc = DateTimeOffset.UtcNow };
        db.Set<SupplierOfferRow>().Add(row);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row, supplier.Name));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> ListAsync(BranchScope scope, Guid productId, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        if (!await db.CatalogProducts.AnyAsync(x => x.TenantId == scope.TenantId && x.Id == productId, ct))
            return new(InventoryStatus.NotFound, null);
        var rows = await (from r in Scoped(db, scope).AsNoTracking()
                          join s in db.Suppliers.AsNoTracking() on new { r.TenantId, Id = r.SupplierId } equals new { s.TenantId, s.Id }
                          where r.ProductId == productId select new { Row = r, s.Name }).ToListAsync(ct);
        return new(InventoryStatus.Success, rows.OrderByDescending(x => x.Row.RecordedAtUtc).ThenBy(x => x.Row.Id)
            .Take(500).Select(x => Info(x.Row, x.Name)).ToArray());
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> CompareAsync(BranchScope scope, Guid productId, decimal quantity, DateOnly date, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == productId && x.Active, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
        var rows = await (from r in Scoped(db, scope).AsNoTracking()
                          join s in db.Suppliers.AsNoTracking() on new { r.TenantId, Id = r.SupplierId } equals new { s.TenantId, s.Id }
                          where r.ProductId == productId && r.ProductVersion == product.Version && s.Active &&
                              r.ValidFrom <= date && r.ValidUntil >= date && r.WithdrawnAtUtc == null
                          select new { Row = r, s.Name }).ToListAsync(ct);
        var eligible = rows.Where(x => x.Row.MinimumQuantity <= quantity)
            .Select(x => Info(x.Row, x.Name)).OrderBy(x => x.UnitCost).ThenBy(x => x.LeadDays).ThenBy(x => x.Id);
        return new(InventoryStatus.Success, eligible.GroupBy(x => x.SupplierId).Select(x => x.First())
            .OrderBy(x => x.UnitCost).ThenBy(x => x.LeadDays).ThenBy(x => x.SupplierId).ToArray());
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<ReplenishmentSuggestion>> SuggestAsync(BranchScope scope, Guid productId,
        decimal reorderPoint, decimal target, decimal purchaseIncrement, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.Id == productId && x.Active, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
        var factor = product.PurchaseFactor / product.StockFactor;
        if (factor <= 0) return new(InventoryStatus.Invalid, null);
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.IsDefault, ct);
        var balance = warehouse is null ? null : await db.InventoryBalances.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.WarehouseId == warehouse.Id && x.ProductId == productId, ct);
        var pending = await (from l in db.PurchaseOrderLines.AsNoTracking()
                             join o in db.PurchaseOrders.AsNoTracking()
                               on new { l.TenantId, l.BranchId, Id = l.OrderId } equals new { o.TenantId, o.BranchId, o.Id }
                             where l.TenantId == scope.TenantId && l.BranchId == scope.BranchId && l.ProductId == productId &&
                                (o.Status == (int)PurchaseOrderStatus.Open || o.Status == (int)PurchaseOrderStatus.PartiallyReceived)
                             select l).ToListAsync(ct);
        var remaining = pending.Where(x => x.OrderedQuantity > x.ReceivedQuantity).ToArray();
        var incompatible = remaining.Any(x => x.ProductVersion != product.Version || x.PurchaseUnitSymbol != product.PurchaseSymbol ||
            x.PurchaseFactorToStock != factor);
        var incoming = remaining.Where(x => x.ProductVersion == product.Version && x.PurchaseUnitSymbol == product.PurchaseSymbol &&
            x.PurchaseFactorToStock == factor).Sum(x => checked((x.OrderedQuantity - x.ReceivedQuantity) * factor));
        var onHand = balance?.Quantity ?? 0m;
        var position = checked(onHand + incoming);
        var suggested = incompatible ? 0m : Replenishment.Suggest(position, reorderPoint, target, factor, purchaseIncrement);
        return new(InventoryStatus.Success, new(onHand, incoming, position, suggested,
            checked(position + suggested * factor), product.StockSymbol, product.PurchaseSymbol, incompatible));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierOfferInfo>> WithdrawAsync(CatalogActor actor, BranchScope scope, Guid offerId, string reason, CancellationToken ct)
    {
        if (actor.TenantId != scope.TenantId || actor.UserId == Guid.Empty || scope.TenantId == Guid.Empty ||
            scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await Scoped(db, scope).SingleOrDefaultAsync(x => x.Id == offerId, ct);
        if (row is null) return new(InventoryStatus.NotFound, null);
        var name = await db.Suppliers.Where(x => x.TenantId == scope.TenantId && x.Id == row.SupplierId).Select(x => x.Name).SingleAsync(ct);
        if (row.WithdrawnAtUtc is not null)
            return row.WithdrawnBy == actor.UserId && row.WithdrawalReason == reason
                ? new(InventoryStatus.AlreadyRecorded, Info(row, name)) : new(InventoryStatus.Conflict, null);
        row.WithdrawalReason = reason;
        row.WithdrawnBy = actor.UserId;
        row.WithdrawnAtUtc = DateTimeOffset.UtcNow;
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row, name));
    }
}
