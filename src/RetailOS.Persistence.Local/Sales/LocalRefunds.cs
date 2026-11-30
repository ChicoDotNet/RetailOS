using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Inventory;
using RetailOS.Application.Sales;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Sales;
using RetailOS.Persistence.Local.Inventory;

namespace RetailOS.Persistence.Local.Sales;

/// <summary>Full same-shift cash training refunds; original sales and cash movements remain immutable.</summary>
public sealed class LocalRefunds(LocalStore store) : IRefundRepository
{
    public async Task<RefundResult> CommitAsync(BranchScope scope, Guid actor, RefundCommand command, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var refunds = db.TrainingRefunds.Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);
        var prior = await refunds.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.RefundId, ct);
        if (prior is not null)
        {
            if (prior.DeviceId != scope.DeviceId || prior.ActorId != actor) return new(RefundStatus.Denied);
            return prior.SaleId == command.SaleId && prior.Reason == command.Reason && prior.Restock == command.Restock
                ? new(RefundStatus.AlreadyRecorded, JsonSerializer.Deserialize<TrainingRefundReceipt>(prior.ReceiptJson))
                : new(RefundStatus.Conflict);
        }
        var sale = await db.TrainingSales.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.Id == command.SaleId, ct);
        if (sale is null) return new(RefundStatus.NotFound);
        if (sale.DeviceId != scope.DeviceId || sale.ActorId != actor) return new(RefundStatus.Denied);
        if (await refunds.AnyAsync(x => x.SaleId == sale.Id, ct)) return new(RefundStatus.Conflict);
        var shift = await db.CashShifts.SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId &&
            x.DeviceId == scope.DeviceId && x.Id == sale.ShiftId && x.ClosedAtUtc == null, ct);
        if (shift is null) return new(RefundStatus.NoOpenOriginalShift);
        if (shift.ActorId != actor) return new(RefundStatus.Denied);
        var original = JsonSerializer.Deserialize<TrainingReceipt>(sale.ReceiptJson);
        if (original is null || !original.Training || original.Total <= 0 || original.SaleId != sale.Id)
            return new(RefundStatus.Conflict);
        if (original.Tenders?.Any(x => x.Kind != TenderKind.Cash) == true)
            return new(RefundStatus.UnsupportedPayment);
        var available = CashDrawerSummary.Close(shift.OpeningFloat, shift.CashSales, shift.CashRefunds, shift.CashIn, shift.CashOut, 0m).Expected;
        if (available < original.Total) return new(RefundStatus.InsufficientCash);
        var now = DateTimeOffset.UtcNow;
        if (command.Restock)
        {
            var source = await db.StockLedger.AsNoTracking().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId &&
                x.ReferenceId == sale.Id && x.Kind == (int)InventoryMovementKind.Sale).ToListAsync(ct);
            var tracked = original.Lines.Where(x => x.StockQuantity > 0).ToArray();
            if (source.Count != tracked.Length) return new(RefundStatus.StockChanged);
            foreach (var line in tracked)
            {
                var matching = source.Where(x => x.ProductId == line.ProductId && x.QuantityDelta == -line.StockQuantity).ToArray();
                var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
                    x.Id == line.ProductId && x.Active, ct);
                if (matching.Length != 1 || product is null || product.Version != line.ProductVersion)
                    return new(RefundStatus.StockChanged);
                var movement = StockMovement.Create(Guid.NewGuid(), line.ProductId, InventoryMovementKind.SaleReturn,
                    line.StockQuantity, null, command.RefundId, command.Reason, actor, now);
                if (await LocalInventoryPurchasing.ApplyStockAsync(db, scope, matching[0].WarehouseId, movement, ct) != InventoryStatus.Success)
                    return new(RefundStatus.StockChanged);
                LocalInventoryPurchasing.AddMovementEvents(db, scope, matching[0].WarehouseId, movement);
            }
        }
        var receipt = new TrainingRefundReceipt(command.RefundId, sale.Id, shift.Id, actor, now, command.Reason, command.Restock, original.Total);
        db.TrainingRefunds.Add(new TrainingRefundRow { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = command.RefundId,
            SaleId = sale.Id, DeviceId = scope.DeviceId, ActorId = actor, AtUtc = now, Reason = command.Reason, Restock = command.Restock,
            ReceiptJson = JsonSerializer.Serialize(receipt),
            EventJson = JsonSerializer.Serialize(new { schemaVersion = 1, eventId = command.RefundId, type = "training.sale.refunded.v1",
                tenantId = scope.TenantId, branchId = scope.BranchId, deviceId = scope.DeviceId, receipt }) });
        shift.CashRefunds = checked(shift.CashRefunds + original.Total);
        shift.Version = checked(shift.Version + 1);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(RefundStatus.Conflict); }
        return new(RefundStatus.Success, receipt);
    }
    public async Task<IReadOnlyList<TrainingRefundReceipt>> ListAsync(BranchScope scope, Guid actor, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var json = await db.TrainingRefunds.AsNoTracking().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId &&
            x.DeviceId == scope.DeviceId && x.ActorId == actor).Select(x => x.ReceiptJson).ToListAsync(ct);
        return json.Select(x => JsonSerializer.Deserialize<TrainingRefundReceipt>(x)!).OrderByDescending(x => x.AtUtc).Take(100).ToArray();
    }
}
