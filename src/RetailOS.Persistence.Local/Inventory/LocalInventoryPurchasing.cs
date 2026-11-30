using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Purchasing;
using RetailOS.Persistence.Local.Catalog;

namespace RetailOS.Persistence.Local.Inventory;

/// <summary>Single-workstation inventory and purchasing adapter. All stock writes and outbox events are atomic.</summary>
public sealed class LocalInventoryPurchasing(LocalStore store) : IInventoryPurchasingRepository
{
    private const string EventKind = "inventory.stock.changed.v1";

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierInfo>> CreateSupplierAsync(CatalogActor actor, SupplierDraft draft, CancellationToken ct = default)
    {
        Supplier supplier;
        try { supplier = Supplier.Create(Guid.NewGuid(), draft.Name, draft.TaxId, draft.Phone, draft.Email); }
        catch (ArgumentException) { return new(InventoryStatus.Invalid, null); }
        await using var db = store.CreateContext();
        var row = new SupplierRow
        {
            TenantId = actor.TenantId, Id = supplier.Id, Name = supplier.Name,
            NormalizedName = supplier.NormalizedName, TaxId = supplier.TaxId, Phone = supplier.Phone,
            Email = supplier.Email, Active = true, CreatedBy = actor.UserId, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Suppliers.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Duplicate, null); }
        return new(InventoryStatus.Success, SupplierInfoOf(row));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierInfo>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        return await db.Suppliers.AsNoTracking().Where(x => x.TenantId == tenantId && x.Active)
            .OrderBy(x => x.NormalizedName).Select(x => new SupplierInfo(x.Id, x.Name, x.TaxId, x.Phone, x.Email, x.Active)).ToListAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<PurchaseOrderInfo>> CreateOrderAsync(CatalogActor actor, Guid branchId, PurchaseOrderDraft draft, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var orderId = draft.OrderId ?? Guid.NewGuid();
        var payload = string.Join("|", draft.SupplierId.ToString("N"), string.Join("|", draft.Lines.OrderBy(x => x.ProductId)
            .Select(x => $"{x.ProductId:N}:{x.ProductVersion}:{x.Quantity.ToString("G29", CultureInfo.InvariantCulture)}:{x.UnitCostPerPurchaseUnit.ToString("G29", CultureInfo.InvariantCulture)}")));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        var prior = await db.PurchaseOrders.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == actor.TenantId &&
            x.BranchId == branchId && x.Id == orderId, ct);
        if (prior is not null)
        {
            if (prior.CreatedBy != actor.UserId || prior.RequestHash != hash) return new(InventoryStatus.Conflict, null);
            return new(InventoryStatus.AlreadyRecorded, await GetOrderInfoAsync(db, actor.TenantId, branchId, orderId, ct));
        }
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == actor.TenantId && x.Id == draft.SupplierId && x.Active, ct);
        if (supplier is null) return new(InventoryStatus.NotFound, null);
        var productIds = draft.Lines.Select(x => x.ProductId).ToArray();
        var products = await db.CatalogProducts.AsNoTracking().Where(x => x.TenantId == actor.TenantId && productIds.Contains(x.Id) && x.Active).ToDictionaryAsync(x => x.Id, ct);
        if (products.Count != productIds.Length) return new(InventoryStatus.NotFound, null);
        var lines = new List<PurchaseOrderLine>();
        foreach (var item in draft.Lines)
        {
            var product = products[item.ProductId];
            if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
            if (product.Version != item.ProductVersion) return new(InventoryStatus.VersionConflict, null);
            var factor = checked(product.PurchaseFactor / product.StockFactor);
            if (factor <= 0m) return new(InventoryStatus.Invalid, null);
            lines.Add(new PurchaseOrderLine(Guid.NewGuid(), product.Id, product.Version, product.PurchaseSymbol,
                factor, item.Quantity, 0m, item.UnitCostPerPurchaseUnit));
        }
        PurchaseOrder order;
        try { order = PurchaseOrder.Create(orderId, supplier.Id, lines); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(InventoryStatus.Invalid, null); }
        var now = DateTimeOffset.UtcNow;
        var number = "OC-" + now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-" + orderId.ToString("N")[..6].ToUpperInvariant();
        db.PurchaseOrders.Add(new PurchaseOrderRow
        {
            TenantId = actor.TenantId, BranchId = branchId, Id = order.Id, SupplierId = supplier.Id,
            Number = number, Status = (int)order.Status, CreatedBy = actor.UserId, CreatedAtUtc = now, UpdatedAtUtc = now, RequestHash = hash
        });
        foreach (var line in order.Lines)
            db.PurchaseOrderLines.Add(new PurchaseOrderLineRow
            {
                TenantId = actor.TenantId, BranchId = branchId, OrderId = order.Id, LineId = line.Id,
                ProductId = line.ProductId, ProductVersion = line.ProductVersion, PurchaseUnitSymbol = line.PurchaseUnitSymbol,
                PurchaseFactorToStock = line.PurchaseFactorToStock, OrderedQuantity = line.OrderedQuantity,
                ReceivedQuantity = 0m, UnitCostPerPurchaseUnit = line.UnitCostPerPurchaseUnit
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InventoryStatus.Success, await GetOrderInfoAsync(db, actor.TenantId, branchId, order.Id, ct));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<PurchaseOrderInfo>> CancelOrderAsync(CatalogActor actor, Guid branchId, Guid orderId, string reason, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await db.PurchaseOrders.SingleOrDefaultAsync(x => x.TenantId == actor.TenantId && x.BranchId == branchId && x.Id == orderId, ct);
        if (row is null) return new(InventoryStatus.NotFound, null);
        if ((PurchaseOrderStatus)row.Status == PurchaseOrderStatus.Cancelled)
        {
            if (row.CancelledBy != actor.UserId || row.CancellationReason != reason) return new(InventoryStatus.Conflict, null);
            return new(InventoryStatus.AlreadyRecorded, await GetOrderInfoAsync(db, actor.TenantId, branchId, orderId, ct));
        }
        if ((PurchaseOrderStatus)row.Status != PurchaseOrderStatus.Open ||
            (await db.PurchaseOrderLines.AsNoTracking().Where(x => x.TenantId == actor.TenantId && x.BranchId == branchId && x.OrderId == orderId)
                .Select(x => x.ReceivedQuantity).ToListAsync(ct)).Any(x => x != 0m))
            return new(InventoryStatus.Conflict, null);
        row.Status = (int)PurchaseOrderStatus.Cancelled;
        row.CancelledBy = actor.UserId;
        row.CancellationReason = reason;
        row.CancelledAtUtc = row.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(InventoryStatus.Success, await GetOrderInfoAsync(db, actor.TenantId, branchId, orderId, ct));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PurchaseOrderInfo>> ListOrdersAsync(Guid tenantId, Guid branchId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var candidates = await db.PurchaseOrders.AsNoTracking().Where(x => x.TenantId == tenantId && x.BranchId == branchId)
            .Select(x => new { x.Id, x.CreatedAtUtc }).ToListAsync(ct);
        var ids = candidates.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).Take(100).Select(x => x.Id).ToList();
        var result = new List<PurchaseOrderInfo>(ids.Count);
        foreach (var id in ids) result.Add(await GetOrderInfoAsync(db, tenantId, branchId, id, ct));
        return result;
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<PurchaseOrderInfo>> ReceiveAsync(CatalogActor actor, BranchScope scope, ReceiptCommand command, CancellationToken ct = default)
    {
        ValidateScope(scope, actor);
        var payload = string.Join("|", command.OrderId.ToString("N"), string.Join("|", command.Lines
            .OrderBy(x => x.OrderLineId).Select(x => x.OrderLineId.ToString("N") + ":" + x.Quantity.ToString("G29", CultureInfo.InvariantCulture))));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var prior = await db.PurchaseReceipts.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.ReceiptId == command.ReceiptId, ct);
        if (prior is not null)
        {
            var existingOrder = await GetOrderInfoAsync(db, scope.TenantId, scope.BranchId, prior.OrderId, ct);
            return prior.OrderId == command.OrderId && prior.PayloadHash == hash
                ? new(InventoryStatus.AlreadyRecorded, existingOrder) : new(InventoryStatus.Conflict, existingOrder);
        }
        var orderRow = await db.PurchaseOrders.SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.Id == command.OrderId, ct);
        if (orderRow is null) return new(InventoryStatus.NotFound, null);
        if ((PurchaseOrderStatus)orderRow.Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled)
            return new(InventoryStatus.Conflict, null);
        var orderLines = await db.PurchaseOrderLines.Where(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.OrderId == command.OrderId).ToListAsync(ct);
        var byId = orderLines.ToDictionary(x => x.LineId);
        if (command.Lines.Any(x => !byId.ContainsKey(x.OrderLineId))) return new(InventoryStatus.NotFound, null);
        var domainLines = orderLines.Select(x => new PurchaseOrderLine(x.LineId, x.ProductId, x.ProductVersion,
            x.PurchaseUnitSymbol, x.PurchaseFactorToStock, x.OrderedQuantity, x.ReceivedQuantity, x.UnitCostPerPurchaseUnit)).ToArray();
        var order = PurchaseOrder.Create(orderRow.Id, orderRow.SupplierId, domainLines);
        var warehouse = await EnsureWarehouseAsync(db, scope.TenantId, scope.BranchId, ct);
        var receiptAt = command.ReceivedAtUtc == default ? DateTimeOffset.UtcNow : command.ReceivedAtUtc.ToUniversalTime();
        var receiptLines = new List<PurchaseReceiptLineRow>();
        var movements = new List<StockMovement>();
        foreach (var item in command.Lines)
        {
            var line = byId[item.OrderLineId];
            if (item.Quantity > line.OrderedQuantity - line.ReceivedQuantity) return new(InventoryStatus.Conflict, null);
            order = order.Receive(item.OrderLineId, item.Quantity);
            var stockQuantity = checked(item.Quantity * line.PurchaseFactorToStock);
            var costPerStockUnit = checked(line.UnitCostPerPurchaseUnit / line.PurchaseFactorToStock);
            var movement = StockMovement.Create(Guid.NewGuid(), line.ProductId, InventoryMovementKind.PurchaseReceipt,
                stockQuantity, costPerStockUnit, command.ReceiptId, null, actor.UserId, receiptAt);
            var stock = await ApplyStockAsync(db, scope, warehouse.Id, movement, ct);
            if (stock == InventoryStatus.InsufficientStock) return new(InventoryStatus.InsufficientStock, null);
            if (stock != InventoryStatus.Success) return new(stock, null);
            line.ReceivedQuantity = checked(line.ReceivedQuantity + item.Quantity);
            movements.Add(movement);
            receiptLines.Add(new PurchaseReceiptLineRow
            {
                TenantId = scope.TenantId, BranchId = scope.BranchId, ReceiptId = command.ReceiptId,
                LineId = Guid.NewGuid(), OrderId = command.OrderId, OrderLineId = line.LineId, ProductId = line.ProductId,
                PurchaseQuantity = item.Quantity, StockQuantity = stockQuantity,
                UnitCostPerStockUnit = costPerStockUnit, MovementId = movement.Id
            });
        }
        orderRow.Status = (int)order.Status;
        orderRow.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.PurchaseReceipts.Add(new PurchaseReceiptRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, ReceiptId = command.ReceiptId, OrderId = command.OrderId,
            PayloadHash = hash, CreatedBy = actor.UserId, CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.PurchaseReceiptLines.AddRange(receiptLines);
        foreach (var movement in movements) AddMovementEvents(db, scope, warehouse.Id, movement);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { return new(InventoryStatus.Conflict, null); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, await GetOrderInfoAsync(db, scope.TenantId, scope.BranchId, command.OrderId, ct));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<PurchaseReceiptInfo>>> ListReceiptsAsync(Guid tenantId, Guid branchId, Guid orderId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        if (!await db.PurchaseOrders.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.BranchId == branchId && x.Id == orderId, ct))
            return new(InventoryStatus.NotFound, null);
        var headers = await db.PurchaseReceipts.AsNoTracking().Where(x => x.TenantId == tenantId && x.BranchId == branchId && x.OrderId == orderId).ToListAsync(ct);
        var lines = await (from r in db.PurchaseReceiptLines.AsNoTracking()
                           join o in db.PurchaseOrderLines.AsNoTracking()
                           on new { r.TenantId, r.BranchId, r.OrderId, LineId = r.OrderLineId }
                           equals new { o.TenantId, o.BranchId, o.OrderId, o.LineId }
                           where r.TenantId == tenantId && r.BranchId == branchId && r.OrderId == orderId
                           select new { r.ReceiptId, Info = new PurchaseReceiptLineInfo(r.OrderLineId, r.ProductId, r.PurchaseQuantity,
                               r.StockQuantity, o.PurchaseUnitSymbol, o.UnitCostPerPurchaseUnit) }).ToListAsync(ct);
        var lookup = lines.ToLookup(x => x.ReceiptId, x => x.Info);
        return new(InventoryStatus.Success, headers.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.ReceiptId)
            .Select(x => new PurchaseReceiptInfo(x.ReceiptId, x.OrderId, x.CreatedAtUtc, x.CreatedBy, lookup[x.ReceiptId].ToArray())).ToArray());
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<PurchaseCostObservation>>> ListPurchaseCostsAsync(Guid tenantId, Guid branchId,
        Guid productId, int limit, CancellationToken ct = default)
    {
        if (limit is < 1 or > 500) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        if (!await db.CatalogProducts.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.Id == productId, ct))
            return new(InventoryStatus.NotFound, null);
        var rows = await (from r in db.PurchaseReceiptLines.AsNoTracking()
                          join h in db.PurchaseReceipts.AsNoTracking()
                            on new { r.TenantId, r.BranchId, r.ReceiptId } equals new { h.TenantId, h.BranchId, h.ReceiptId }
                          join l in db.PurchaseOrderLines.AsNoTracking()
                            on new { r.TenantId, r.BranchId, r.OrderId, LineId = r.OrderLineId }
                            equals new { l.TenantId, l.BranchId, l.OrderId, l.LineId }
                          join o in db.PurchaseOrders.AsNoTracking()
                            on new { r.TenantId, r.BranchId, Id = r.OrderId } equals new { o.TenantId, o.BranchId, o.Id }
                          join s in db.Suppliers.AsNoTracking()
                            on new { o.TenantId, Id = o.SupplierId } equals new { s.TenantId, s.Id }
                          where r.TenantId == tenantId && r.BranchId == branchId && r.ProductId == productId
                          select new PurchaseCostObservation(r.ReceiptId, r.OrderId, s.Id, s.Name, h.CreatedAtUtc,
                              l.ProductVersion, l.PurchaseUnitSymbol, l.PurchaseFactorToStock, r.PurchaseQuantity, r.StockQuantity,
                              l.UnitCostPerPurchaseUnit, r.UnitCostPerStockUnit)).ToListAsync(ct);
        return new(InventoryStatus.Success, rows.OrderByDescending(x => x.RecordedAtUtc)
            .ThenBy(x => x.ReceiptId).Take(limit).ToArray());
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<StockInfo>> AdjustAsync(CatalogActor actor, BranchScope scope, StockAdjustmentDraft draft, CancellationToken ct = default)
    {
        ValidateScope(scope, actor);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.Id == draft.ProductId && x.Active, ct);
        if (product is null || (ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.NotFound, null);
        if (product.Version != draft.ProductVersion) return new(InventoryStatus.VersionConflict, null);
        var prior = await db.StockLedger.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.MovementId == draft.MovementId, ct);
        if (prior is not null)
        {
            var same = prior.ProductId == draft.ProductId && prior.Kind == (int)draft.Kind &&
                prior.QuantityDelta == (draft.Kind == InventoryMovementKind.AdjustmentOut ? -draft.Quantity : draft.Quantity) &&
                prior.CostPerStockUnit == draft.CostPerStockUnit && prior.Reason == draft.Reason.Trim() &&
                prior.ActorId == actor.UserId && (draft.OccurredAtUtc == default || prior.OccurredAtUtc == draft.OccurredAtUtc.ToUniversalTime());
            var stockPrior = await StockInfoAsync(db, scope.TenantId, scope.BranchId, product, ct);
            return same ? new(InventoryStatus.AlreadyRecorded, stockPrior) : new(InventoryStatus.Conflict, stockPrior);
        }
        var warehouse = await EnsureWarehouseAsync(db, scope.TenantId, scope.BranchId, ct);
        if (draft.Kind == InventoryMovementKind.Opening && await db.StockLedger.AnyAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.WarehouseId == warehouse.Id && x.ProductId == product.Id, ct))
            return new(InventoryStatus.Duplicate, null);
        StockMovement movement;
        try
        {
            movement = StockMovement.Create(draft.MovementId, product.Id, draft.Kind, draft.Quantity,
                draft.CostPerStockUnit, null, draft.Reason, actor.UserId,
                draft.OccurredAtUtc == default ? DateTimeOffset.UtcNow : draft.OccurredAtUtc);
        }
        catch (ArgumentException) { return new(InventoryStatus.Invalid, null); }
        var status = await ApplyStockAsync(db, scope, warehouse.Id, movement, ct);
        if (status != InventoryStatus.Success) return new(status, null);
        AddMovementEvents(db, scope, warehouse.Id, movement);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { return new(InventoryStatus.Conflict, null); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, await StockInfoAsync(db, scope.TenantId, scope.BranchId, product, ct));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<StockInfo>> GetStockAsync(Guid tenantId, Guid branchId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || branchId == Guid.Empty || productId == Guid.Empty) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == productId, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        return new(InventoryStatus.Success, await StockInfoAsync(db, tenantId, branchId, product, ct));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StockMovementInfo>> GetLedgerAsync(Guid tenantId, Guid branchId, Guid productId, int limit, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.BranchId == branchId && x.IsDefault, ct);
        if (warehouse is null) return [];
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == productId, ct);
        if (product is null) return [];
        var rows = await db.StockLedger.AsNoTracking().Where(x => x.TenantId == tenantId && x.BranchId == branchId &&
            x.WarehouseId == warehouse.Id && x.ProductId == productId).ToListAsync(ct);
        return rows.OrderByDescending(x => x.OccurredAtUtc).ThenBy(x => x.MovementId).Take(limit)
            .Select(x => new StockMovementInfo(x.MovementId, (InventoryMovementKind)x.Kind,
                x.QuantityDelta, product.StockSymbol, x.CostPerStockUnit, x.ReferenceId, x.Reason, x.ActorId, x.OccurredAtUtc)).ToArray();
    }

    internal static async Task<InventoryStatus> ApplyStockAsync(LocalDbContext db, BranchScope scope, Guid warehouseId,
        StockMovement movement, CancellationToken ct)
    {
        var balance = await db.InventoryBalances.SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.WarehouseId == warehouseId && x.ProductId == movement.ProductId, ct);
        StockBalance next;
        try { next = new StockBalance(balance?.Quantity ?? 0m).Apply(movement); }
        catch (InvalidOperationException) { return InventoryStatus.InsufficientStock; }
        var now = movement.OccurredAtUtc;
        if (balance is null)
        {
            db.InventoryBalances.Add(new InventoryBalanceRow
            {
                TenantId = scope.TenantId, BranchId = scope.BranchId, WarehouseId = warehouseId,
                ProductId = movement.ProductId, Quantity = next.Quantity, UpdatedAtUtc = now, Version = 1
            });
        }
        else
        {
            balance.Quantity = next.Quantity;
            balance.UpdatedAtUtc = now;
            balance.Version = checked(balance.Version + 1);
        }
        return InventoryStatus.Success;
    }

    internal static void AddMovementEvents(LocalDbContext db, BranchScope scope, Guid warehouseId, StockMovement movement)
    {
        db.StockLedger.Add(new StockLedgerRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, MovementId = movement.Id, WarehouseId = warehouseId,
            ProductId = movement.ProductId, Kind = (int)movement.Kind, QuantityDelta = movement.QuantityDelta,
            CostPerStockUnit = movement.CostPerStockUnit, ReferenceId = movement.ReferenceId, Reason = movement.Reason,
            ActorId = movement.ActorId, OccurredAtUtc = movement.OccurredAtUtc
        });
        db.Movements.Add(new MovementRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, MovementId = movement.Id, DeviceId = scope.DeviceId,
            ProductId = movement.ProductId, Quantity = movement.QuantityDelta, OccurredAtUtc = movement.OccurredAtUtc
        });
        db.Outbox.Add(new OutboxRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, MovementId = movement.Id, DeviceId = scope.DeviceId,
            Kind = EventKind, OccurredAtUtc = movement.OccurredAtUtc,
            Payload = JsonSerializer.Serialize(new
            {
                schemaVersion = 1, eventId = movement.Id, tenantId = scope.TenantId, branchId = scope.BranchId,
                deviceId = scope.DeviceId, warehouseId, productId = movement.ProductId, kind = movement.Kind.ToString(),
                quantityDelta = movement.QuantityDelta, costPerStockUnit = movement.CostPerStockUnit,
                referenceId = movement.ReferenceId, reason = movement.Reason, actorId = movement.ActorId,
                occurredAtUtc = movement.OccurredAtUtc
            })
        });
    }

    internal static async Task<WarehouseRow> EnsureWarehouseAsync(LocalDbContext db, Guid tenantId, Guid branchId, CancellationToken ct)
    {
        var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.BranchId == branchId && x.IsDefault, ct);
        if (warehouse is not null) return warehouse;
        warehouse = new WarehouseRow
        {
            TenantId = tenantId, BranchId = branchId, Id = Guid.NewGuid(), Name = "Almacén principal",
            NormalizedName = "ALMACEN PRINCIPAL", IsDefault = true
        };
        db.Warehouses.Add(warehouse);
        return warehouse;
    }

    private static async Task<StockInfo> StockInfoAsync(LocalDbContext db, Guid tenantId, Guid branchId, CatalogProductRow product, CancellationToken ct)
    {
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.BranchId == branchId && x.IsDefault, ct);
        var balance = warehouse is null ? null : await db.InventoryBalances.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.BranchId == branchId && x.WarehouseId == warehouse.Id && x.ProductId == product.Id, ct);
        return new(product.Id, product.Sku, product.Name, product.StockSymbol, warehouse?.Name ?? "Almacén principal",
            balance?.Quantity ?? 0m, balance?.UpdatedAtUtc ?? DateTimeOffset.MinValue);
    }

    private static async Task<PurchaseOrderInfo> GetOrderInfoAsync(LocalDbContext db, Guid tenantId, Guid branchId, Guid orderId, CancellationToken ct)
    {
        var order = await db.PurchaseOrders.AsNoTracking().SingleAsync(x => x.TenantId == tenantId && x.BranchId == branchId && x.Id == orderId, ct);
        var supplier = await db.Suppliers.AsNoTracking().SingleAsync(x => x.TenantId == tenantId && x.Id == order.SupplierId, ct);
        var lines = await (from line in db.PurchaseOrderLines.AsNoTracking()
                           join product in db.CatalogProducts.AsNoTracking() on new { line.TenantId, line.ProductId } equals new { product.TenantId, ProductId = product.Id }
                           where line.TenantId == tenantId && line.BranchId == branchId && line.OrderId == orderId
                           orderby product.Sku
                           select new PurchaseOrderLineInfo(line.LineId, line.ProductId, product.Sku, product.Name, line.ProductVersion,
                               line.PurchaseUnitSymbol, line.PurchaseFactorToStock, line.OrderedQuantity, line.ReceivedQuantity,
                               line.UnitCostPerPurchaseUnit)).ToListAsync(ct);
        return new(order.Id, order.Number, order.SupplierId, supplier.Name, (PurchaseOrderStatus)order.Status, lines, order.CreatedAtUtc, order.CancellationReason, order.CancelledBy, order.CancelledAtUtc);
    }

    private static SupplierInfo SupplierInfoOf(SupplierRow row) => new(row.Id, row.Name, row.TaxId, row.Phone, row.Email, row.Active);

    private static void ValidateScope(BranchScope scope, CatalogActor actor)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (scope.TenantId == Guid.Empty || scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty ||
            actor.TenantId != scope.TenantId || actor.UserId == Guid.Empty)
            throw new ArgumentException("Authenticated tenant, branch, device and actor are required.");
    }
}
