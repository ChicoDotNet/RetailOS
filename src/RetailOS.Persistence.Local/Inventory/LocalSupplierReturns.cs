using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Inventory;

namespace RetailOS.Persistence.Local.Inventory;

public sealed class LocalSupplierReturns(LocalStore store) : ISupplierReturnRepository
{
    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierReturnInfo>> ReturnAsync(CatalogActor actor, BranchScope scope,
        SupplierReturnCommand command, CancellationToken ct = default)
    {
        if (actor.TenantId != scope.TenantId) return new(InventoryStatus.Denied, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var existing = await db.SupplierReturns.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.Id == command.ReturnId, ct);
        if (existing is not null)
        {
            var same = existing.SupplierId == command.SupplierId && existing.ProductId == command.ProductId &&
                existing.ProductVersion == command.ProductVersion && existing.Quantity == command.Quantity &&
                existing.PurchaseReceiptId == command.PurchaseReceiptId && existing.Reason == command.Reason &&
                existing.OccurredAtUtc == command.OccurredAtUtc.ToUniversalTime() && existing.ActorId == actor.UserId;
            return same
                ? new(InventoryStatus.AlreadyRecorded, Info(existing))
                : new(InventoryStatus.Conflict, Info(existing));
        }

        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.Id == command.ProductId && x.Active, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        if (product.Version != command.ProductVersion) return new(InventoryStatus.VersionConflict, null);
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.Id == command.SupplierId && x.Active, ct);
        if (supplier is null) return new(InventoryStatus.NotFound, null);

        var receipt = await (from r in db.PurchaseReceipts.AsNoTracking()
                             join order in db.PurchaseOrders.AsNoTracking()
                                 on new { r.TenantId, r.BranchId, Id = r.OrderId }
                                 equals new { order.TenantId, order.BranchId, order.Id }
                             where r.TenantId == scope.TenantId && r.BranchId == scope.BranchId &&
                                   r.ReceiptId == command.PurchaseReceiptId &&
                                   order.SupplierId == command.SupplierId
                             select r).SingleOrDefaultAsync(ct);
        if (receipt is null) return new(InventoryStatus.Conflict, null);

        var warehouse = await LocalInventoryPurchasing.EnsureWarehouseAsync(db, scope.TenantId, scope.BranchId, ct);
        var movement = StockMovement.Create(command.ReturnId, command.ProductId, InventoryMovementKind.SupplierReturn,
            command.Quantity, null, command.ReturnId, command.Reason, actor.UserId, command.OccurredAtUtc);
        // Check current stock first; no SaveChanges occurs until all receipt constraints are also satisfied.
        var stockStatus = await LocalInventoryPurchasing.ApplyStockAsync(db, scope, warehouse.Id, movement, ct);
        if (stockStatus != InventoryStatus.Success) return new(stockStatus, null);

        var receivedStock = await db.PurchaseReceiptLines.AsNoTracking()
            .Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId &&
                        x.ReceiptId == command.PurchaseReceiptId && x.ProductId == command.ProductId)
            .SumAsync(x => (decimal?)x.StockQuantity, ct) ?? 0m;
        if (receivedStock <= 0) return new(InventoryStatus.Conflict, null);
        var returned = await db.SupplierReturns.AsNoTracking()
            .Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId &&
                        x.PurchaseReceiptId == command.PurchaseReceiptId && x.ProductId == command.ProductId)
            .SumAsync(x => (decimal?)x.Quantity, ct) ?? 0m;
        if (checked(returned + command.Quantity) > receivedStock) return new(InventoryStatus.Conflict, null);

        LocalInventoryPurchasing.AddMovementEvents(db, scope, warehouse.Id, movement);

        var row = new SupplierReturnRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, Id = command.ReturnId,
            SupplierId = command.SupplierId, ProductId = command.ProductId, ProductVersion = command.ProductVersion,
            PurchaseReceiptId = command.PurchaseReceiptId, Quantity = command.Quantity,
            Reason = command.Reason, ActorId = actor.UserId, OccurredAtUtc = command.OccurredAtUtc.ToUniversalTime()
        };
        db.SupplierReturns.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierReturnInfo>> ListAsync(Guid tenantId, Guid branchId, Guid productId,
        int limit, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var rows = await db.SupplierReturns.AsNoTracking().Where(x =>
            x.TenantId == tenantId && x.BranchId == branchId && x.ProductId == productId).ToListAsync(ct);
        return rows.OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id).Take(limit)
            .Select(Info).ToArray();
    }

    private static SupplierReturnInfo Info(SupplierReturnRow x) =>
        new(x.Id, x.SupplierId, x.ProductId, x.PurchaseReceiptId, -x.Quantity,
            x.Reason, x.ActorId, x.OccurredAtUtc);
}
