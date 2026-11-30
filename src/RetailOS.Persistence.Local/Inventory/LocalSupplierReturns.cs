using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Inventory;

namespace RetailOS.Persistence.Local.Inventory;

/// <summary>Receipt-bound supplier returns in the local transactional stock ledger.</summary>
public sealed class LocalSupplierReturns(LocalStore store) : ISupplierReturnRepository
{
    private static IQueryable<SupplierReturnRow> Scoped(LocalDbContext db, BranchScope scope) =>
        db.Set<SupplierReturnRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);
    private static SupplierReturnInfo Info(SupplierReturnRow r) => new(r.Id, r.ReceiptId, r.OrderId, r.OrderLineId, r.ProductId,
        r.Quantity, r.PurchaseUnit, r.StockQuantity, r.NetAmount, r.Reason, r.ActorId, r.RecordedAtUtc, r.MovementId);

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierReturnInfo>> RecordAsync(CatalogActor actor, BranchScope scope, SupplierReturnDraft draft, CancellationToken ct)
    {
        if (actor.TenantId != scope.TenantId || actor.UserId == Guid.Empty || scope.TenantId == Guid.Empty ||
            scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var prior = await Scoped(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.Id, ct);
        if (prior is not null)
            return prior.ActorId == actor.UserId && prior.ReceiptId == draft.ReceiptId && prior.OrderLineId == draft.OrderLineId &&
                prior.Quantity == draft.Quantity && prior.Reason == draft.Reason
                ? new(InventoryStatus.AlreadyRecorded, Info(prior)) : new(InventoryStatus.Conflict, null);

        var receipt = await db.PurchaseReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.ReceiptId == draft.ReceiptId, ct);
        if (receipt is null) return new(InventoryStatus.NotFound, null);
        var receiptLine = await db.PurchaseReceiptLines.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.ReceiptId == receipt.ReceiptId && x.OrderLineId == draft.OrderLineId, ct);
        if (receiptLine is null) return new(InventoryStatus.NotFound, null);
        var line = await db.PurchaseOrderLines.AsNoTracking().SingleAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.OrderId == receipt.OrderId && x.LineId == draft.OrderLineId, ct);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == line.ProductId, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        // A historical stock quantity cannot safely be deducted if its current unit/version is no longer identical.
        if (product.Version != line.ProductVersion || product.PurchaseSymbol != line.PurchaseUnitSymbol ||
            product.PurchaseFactor / product.StockFactor != line.PurchaseFactorToStock)
            return new(InventoryStatus.VersionConflict, null);
        if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
        var quantity = checked(draft.Quantity * line.PurchaseFactorToStock);
        if (quantity <= 0 || ((QuantityDimension)product.Dimension == QuantityDimension.Piece &&
            quantity * product.StockFactor != decimal.Truncate(quantity * product.StockFactor)))
            return new(InventoryStatus.Invalid, null);
        var existing = await Scoped(db, scope).AsNoTracking().Where(x => x.ReceiptId == receipt.ReceiptId).ToListAsync(ct);
        if (draft.Quantity > receiptLine.PurchaseQuantity - existing.Where(x => x.OrderLineId == line.LineId).Sum(x => x.Quantity))
            return new(InventoryStatus.Conflict, null);
        var warehouse = await LocalInventoryPurchasing.EnsureWarehouseAsync(db, scope.TenantId, scope.BranchId, ct);
        var now = DateTimeOffset.UtcNow;
        var movement = StockMovement.Create(Guid.NewGuid(), line.ProductId, InventoryMovementKind.PurchaseReturn,
            quantity, receiptLine.UnitCostPerStockUnit, draft.Id, draft.Reason, actor.UserId, now);
        var status = await LocalInventoryPurchasing.ApplyStockAsync(db, scope, warehouse.Id, movement, ct);
        if (status != InventoryStatus.Success) return new(status, null);
        // Round cumulatively over the entire receipt so partial returns never exceed the rounded original receipt.
        var previousRaw = existing.Sum(x => x.Quantity * x.UnitCostPerPurchaseUnit);
        var net = decimal.Round(checked(previousRaw + draft.Quantity * line.UnitCostPerPurchaseUnit), 2, MidpointRounding.AwayFromZero)
            - decimal.Round(previousRaw, 2, MidpointRounding.AwayFromZero);
        var row = new SupplierReturnRow { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = draft.Id,
            ReceiptId = receipt.ReceiptId, ReceiptLineId = receiptLine.LineId, OrderId = receipt.OrderId, OrderLineId = line.LineId,
            ProductId = line.ProductId, Quantity = draft.Quantity, PurchaseUnit = line.PurchaseUnitSymbol,
            StockQuantity = quantity, UnitCostPerPurchaseUnit = line.UnitCostPerPurchaseUnit, NetAmount = net,
            Reason = draft.Reason, ActorId = actor.UserId, RecordedAtUtc = now, MovementId = movement.Id };
        db.Set<SupplierReturnRow>().Add(row);
        LocalInventoryPurchasing.AddMovementEvents(db, scope, warehouse.Id, movement);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row));
    }
    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<SupplierReturnInfo>>> ListAsync(BranchScope scope, Guid receiptId, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        if (!await db.PurchaseReceipts.AnyAsync(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.ReceiptId == receiptId, ct))
            return new(InventoryStatus.NotFound, null);
        var rows = await Scoped(db, scope).AsNoTracking().Where(x => x.ReceiptId == receiptId).ToListAsync(ct);
        return new(InventoryStatus.Success, rows.OrderByDescending(x => x.RecordedAtUtc).ThenBy(x => x.Id).Select(Info).ToArray());
    }
}
