using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Inventory;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Sales;
using RetailOS.Persistence.Local.Inventory;
using RetailOS.Persistence.Local.Pricing;

namespace RetailOS.Persistence.Local.Sales;

/// <summary>Net-price training sale with cash and synthetic external references. All effects commit together in the same SQLite database.</summary>
public sealed class LocalCheckout(LocalStore store) : ICheckoutRepository
{
    private static string Hash(CheckoutCommand command)
    {
        // Preserve hashes of sales committed before mixed payments existed.
        var lines = command.Lines.OrderBy(x => x.Quote.ProductId).ToArray();
        var bytes = command.Tenders is null
            ? JsonSerializer.SerializeToUtf8Bytes(new { command.ListId, command.CashReceived, Lines = lines })
            : JsonSerializer.SerializeToUtf8Bytes(new { command.ListId, command.CashReceived, Lines = lines, command.Tenders });
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
    public async Task<CheckoutResult> CommitAsync(BranchScope scope, Guid actor, CheckoutCommand command, CancellationToken ct)
    {
        var hash = Hash(command);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var prior = await db.TrainingSales.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.Id == command.SaleId, ct);
        if (prior is not null)
        {
            if (prior.ActorId != actor || prior.DeviceId != scope.DeviceId) return new(CheckoutStatus.Denied);
            return prior.RequestHash == hash
                ? new(CheckoutStatus.AlreadyRecorded, JsonSerializer.Deserialize<TrainingReceipt>(prior.ReceiptJson))
                : new(CheckoutStatus.Conflict);
        }
        IReadOnlyList<Tender> tenders = command.Tenders ?? [new(TenderKind.Cash, command.CashReceived)];
        var references = tenders.Where(x => x.Kind != TenderKind.Cash)
            .Select(x => x.ExternalReference!.Trim().ToUpperInvariant()).ToArray();
        if (references.Length > 0 && await db.TrainingPaymentReferences.AnyAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && references.Contains(x.Reference), ct))
            return new(CheckoutStatus.ReferenceAlreadyUsed);
        var shift = await db.CashShifts.SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.DeviceId == scope.DeviceId && x.ClosedAtUtc == null, ct);
        if (shift is null) return new(CheckoutStatus.NoOpenShift);
        if (shift.ActorId != actor) return new(CheckoutStatus.Denied);
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.IsDefault, ct);
        var now = DateTimeOffset.UtcNow;
        var lines = new List<SaleLineReceipt>();
        foreach (var line in command.Lines)
        {
            var q = line.Quote;
            var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
                x.Id == q.ProductId && x.Active, ct);
            if (product is null || product.Version != q.ProductVersion) return new(CheckoutStatus.PriceChanged);
            var price = await LocalPriceBook.QuoteInContextAsync(db, scope.TenantId, scope.BranchId, q.ProductId, command.ListId, q.Quantity, now, ct);
            if (price.Status != PriceBookStatus.Success || price.Value is not { } valid || valid.RuleId != q.RuleId ||
                valid.RuleVersion != q.RuleVersion || valid.UnitPrice != q.UnitPrice || product.Sku != q.Sku ||
                product.Name != q.Name || product.SaleSymbol != q.Unit) return new(CheckoutStatus.PriceChanged);
            if (valid.RequiresApproval || line.RequiresApproval) return new(CheckoutStatus.ApprovalRequired);
            var saleUnit = UnitOfMeasure.Create(product.SaleSymbol, (QuantityDimension)product.Dimension, product.SaleFactor);
            var stockUnit = UnitOfMeasure.Create(product.StockSymbol, (QuantityDimension)product.Dimension, product.StockFactor);
            var stockQty = saleUnit.ConvertTo(q.Quantity, stockUnit);
            var tracked = (ProductKind)product.Kind == ProductKind.Stocked;
            if (tracked)
            {
                if (warehouse is null || stockQty <= 0) return new(CheckoutStatus.InsufficientStock);
                var movement = StockMovement.Create(Guid.NewGuid(), q.ProductId, InventoryMovementKind.Sale,
                    stockQty, null, command.SaleId, null, actor, now);
                if (await LocalInventoryPurchasing.ApplyStockAsync(db, scope, warehouse.Id, movement, ct) != InventoryStatus.Success)
                    return new(CheckoutStatus.InsufficientStock);
                LocalInventoryPurchasing.AddMovementEvents(db, scope, warehouse.Id, movement);
            }
            lines.Add(new(q.ProductId, q.ProductVersion, q.RuleId, q.RuleVersion, product.Sku, product.Name,
                product.SaleSymbol, q.Quantity, tracked ? stockQty : 0m, valid.UnitPrice, line.Net));
        }
        var settlement = CashSettlement.Calculate(lines.Sum(x => x.Net), tenders);
        var receipt = new TrainingReceipt(command.SaleId, shift.Id, actor, now, lines.ToArray(), settlement.Total,
            command.CashReceived, settlement.Change, Tenders: command.Tenders);
        var json = JsonSerializer.Serialize(receipt);
        db.TrainingSales.Add(new TrainingSaleRow { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = command.SaleId,
            DeviceId = scope.DeviceId, ShiftId = shift.Id, ActorId = actor, AtUtc = now, RequestHash = hash, ReceiptJson = json });
        foreach (var reference in references)
            db.TrainingPaymentReferences.Add(new TrainingPaymentReferenceRow { TenantId = scope.TenantId,
                BranchId = scope.BranchId, Reference = reference, SaleId = command.SaleId });
        db.SaleEvents.Add(new SaleEventRow { TenantId = scope.TenantId, BranchId = scope.BranchId, SaleId = command.SaleId,
            Payload = JsonSerializer.Serialize(new { schemaVersion = 1, eventId = command.SaleId, type = "training.sale.committed.v1",
                tenantId = scope.TenantId, branchId = scope.BranchId, deviceId = scope.DeviceId, receipt }) });
        shift.CashSales = checked(shift.CashSales + settlement.NetCash);
        shift.Version = checked(shift.Version + 1);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(CheckoutStatus.Conflict); }
        return new(CheckoutStatus.Success, receipt);
    }

    public async Task<IReadOnlyList<TrainingReceipt>> PendingAsync(BranchScope scope, Guid actor, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var json = await (from sale in db.TrainingSales.AsNoTracking()
                          join pending in db.SaleEvents.AsNoTracking() on new { sale.TenantId, sale.BranchId, SaleId = sale.Id }
                              equals new { pending.TenantId, pending.BranchId, pending.SaleId }
                          where sale.TenantId == scope.TenantId && sale.BranchId == scope.BranchId &&
                              sale.DeviceId == scope.DeviceId && sale.ActorId == actor
                          select sale.ReceiptJson).ToListAsync(ct);
        return json.Select(x => JsonSerializer.Deserialize<TrainingReceipt>(x)!).OrderByDescending(x => x.AtUtc).Take(100).ToArray();
    }
}
