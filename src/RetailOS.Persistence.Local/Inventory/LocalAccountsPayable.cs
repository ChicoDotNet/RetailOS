using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Persistence.Local.Inventory;

public sealed class LocalAccountsPayable(LocalStore store) : IAccountsPayableRepository
{
    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierInvoiceInfo>> CreateInvoiceAsync(CatalogActor actor, BranchScope scope,
        SupplierInvoiceDraft draft, CancellationToken ct = default)
    {
        if (actor.TenantId != scope.TenantId) return new(InventoryStatus.Denied, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.Id == draft.SupplierId && x.Active, ct);
        if (supplier is null) return new(InventoryStatus.NotFound, null);

        var normalized = draft.Reference.Normalize().ToUpperInvariant();
        var prior = await db.SupplierInvoices.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.Id == draft.InvoiceId, ct);
        if (prior is not null)
        {
            var same = prior.SupplierId == draft.SupplierId && prior.NormalizedReference == normalized &&
                prior.IssuedAtUtc == draft.IssuedAtUtc.ToUniversalTime() &&
                prior.DueAtUtc == draft.DueAtUtc.ToUniversalTime() && prior.Total == draft.Total &&
                prior.PurchaseOrderId == draft.PurchaseOrderId;
            return same
                ? new(InventoryStatus.AlreadyRecorded, InvoiceInfo(prior, supplier.Name))
                : new(InventoryStatus.Conflict, InvoiceInfo(prior, supplier.Name));
        }

        if (await db.SupplierInvoices.AnyAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.SupplierId == draft.SupplierId &&
            x.NormalizedReference == normalized, ct))
            return new(InventoryStatus.Duplicate, null);

        if (draft.PurchaseOrderId is Guid orderId)
        {
            var order = await db.PurchaseOrders.AsNoTracking().SingleOrDefaultAsync(x =>
                x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.Id == orderId, ct);
            if (order is null) return new(InventoryStatus.NotFound, null);
            if (order.SupplierId != draft.SupplierId) return new(InventoryStatus.Conflict, null);
        }

        var now = DateTimeOffset.UtcNow;
        var row = new SupplierInvoiceRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, Id = draft.InvoiceId,
            SupplierId = draft.SupplierId, Reference = draft.Reference, NormalizedReference = normalized,
            IssuedAtUtc = draft.IssuedAtUtc.ToUniversalTime(), DueAtUtc = draft.DueAtUtc.ToUniversalTime(),
            Total = draft.Total, Paid = 0m, Status = (int)PayableStatus.Open,
            PurchaseOrderId = draft.PurchaseOrderId, Version = 1, CreatedBy = actor.UserId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.SupplierInvoices.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, InvoiceInfo(row, supplier.Name));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierInvoiceInfo>> ListOpenAsync(Guid tenantId, Guid branchId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var rows = await (from invoice in db.SupplierInvoices.AsNoTracking()
                          join supplier in db.Suppliers.AsNoTracking()
                              on new { invoice.TenantId, Id = invoice.SupplierId } equals new { supplier.TenantId, supplier.Id }
                          where invoice.TenantId == tenantId && invoice.BranchId == branchId &&
                                invoice.Status != (int)PayableStatus.Paid
                          select new { Invoice = invoice, Supplier = supplier.Name }).ToListAsync(ct);
        return rows.OrderBy(x => x.Invoice.DueAtUtc).ThenBy(x => x.Supplier, StringComparer.Ordinal)
            .ThenBy(x => x.Invoice.Reference, StringComparer.Ordinal)
            .Select(x => InvoiceInfo(x.Invoice, x.Supplier)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierInvoiceInfo>> PayAsync(CatalogActor actor, BranchScope scope,
        SupplierPaymentCommand command, CancellationToken ct = default)
    {
        if (actor.TenantId != scope.TenantId) return new(InventoryStatus.Denied, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var existingPayment = await db.SupplierPayments.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.Id == command.PaymentId, ct);
        if (existingPayment is not null)
        {
            var invoice = await InvoiceWithSupplierAsync(db, scope.TenantId, scope.BranchId, existingPayment.InvoiceId, ct);
            if (invoice is null) return new(InventoryStatus.Conflict, null);
            var same = existingPayment.InvoiceId == command.InvoiceId && existingPayment.Amount == command.Amount &&
                existingPayment.PaidAtUtc == command.PaidAtUtc.ToUniversalTime() &&
                existingPayment.Method == command.Method && existingPayment.Reference == command.Reference &&
                existingPayment.ActorId == actor.UserId;
            return same
                ? new(InventoryStatus.AlreadyRecorded, InvoiceInfo(invoice.Value.Invoice, invoice.Value.SupplierName))
                : new(InventoryStatus.Conflict, InvoiceInfo(invoice.Value.Invoice, invoice.Value.SupplierName));
        }

        var pair = await InvoiceWithSupplierAsync(db, scope.TenantId, scope.BranchId, command.InvoiceId, ct, tracking: true);
        if (pair is null) return new(InventoryStatus.NotFound, null);
        var row = pair.Value.Invoice;
        if ((PayableStatus)row.Status == PayableStatus.Paid) return new(InventoryStatus.Conflict, InvoiceInfo(row, pair.Value.SupplierName));
        var balance = checked(row.Total - row.Paid);
        if (command.Amount > balance) return new(InventoryStatus.Invalid, InvoiceInfo(row, pair.Value.SupplierName));

        row.Paid = checked(row.Paid + command.Amount);
        row.Status = row.Paid == row.Total ? (int)PayableStatus.Paid : (int)PayableStatus.PartiallyPaid;
        row.Version = checked(row.Version + 1);
        row.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.SupplierPayments.Add(new SupplierPaymentRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, Id = command.PaymentId,
            InvoiceId = row.Id, Amount = command.Amount, PaidAtUtc = command.PaidAtUtc.ToUniversalTime(),
            Method = command.Method, Reference = command.Reference, ActorId = actor.UserId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException) { return new(InventoryStatus.Conflict, null); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, InvoiceInfo(row, pair.Value.SupplierName));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierPaymentInfo>> PaymentHistoryAsync(Guid tenantId, Guid branchId,
        Guid invoiceId, int limit, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var rows = await db.SupplierPayments.AsNoTracking().Where(x => x.TenantId == tenantId &&
            x.BranchId == branchId && x.InvoiceId == invoiceId).ToListAsync(ct);
        return rows.OrderByDescending(x => x.PaidAtUtc).ThenByDescending(x => x.CreatedAtUtc).Take(limit)
            .Select(x => new SupplierPaymentInfo(x.Id, x.InvoiceId, x.Amount, x.PaidAtUtc,
                x.Method, x.Reference, x.ActorId)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<PurchaseReconciliationInfo>> ReconcileAsync(Guid tenantId, Guid branchId,
        Guid invoiceId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var invoice = await db.SupplierInvoices.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.BranchId == branchId && x.Id == invoiceId, ct);
        if (invoice is null) return new(InventoryStatus.NotFound, null);
        if (invoice.PurchaseOrderId is not Guid orderId) return new(InventoryStatus.Invalid, null);

        var orderLines = await db.PurchaseOrderLines.AsNoTracking().Where(x =>
            x.TenantId == tenantId && x.BranchId == branchId && x.OrderId == orderId).ToListAsync(ct);
        if (orderLines.Count == 0) return new(InventoryStatus.NotFound, null);
        var orderNet = orderLines.Sum(x => checked(x.OrderedQuantity * x.UnitCostPerPurchaseUnit));

        var receiptLines = await db.PurchaseReceiptLines.AsNoTracking().Where(x =>
            x.TenantId == tenantId && x.BranchId == branchId && x.OrderId == orderId).ToListAsync(ct);
        var costs = orderLines.ToDictionary(x => x.LineId, x => x.UnitCostPerPurchaseUnit);
        decimal receivedNet = 0m;
        foreach (var line in receiptLines)
            if (costs.TryGetValue(line.OrderLineId, out var unitCost))
                receivedNet = checked(receivedNet + checked(line.PurchaseQuantity * unitCost));

        return new(InventoryStatus.Success, new(invoice.Id, orderId, orderNet, receivedNet,
            invoice.Total, checked(invoice.Total - receivedNet), checked(orderNet - receivedNet)));
    }

    private static SupplierInvoiceInfo InvoiceInfo(SupplierInvoiceRow x, string supplierName) =>
        new(x.Id, x.SupplierId, supplierName, x.Reference, x.IssuedAtUtc, x.DueAtUtc,
            x.Total, x.Paid, checked(x.Total - x.Paid), (PayableStatus)x.Status,
            x.PurchaseOrderId, x.Version);

    private static async Task<(SupplierInvoiceRow Invoice, string SupplierName)?> InvoiceWithSupplierAsync(
        LocalDbContext db, Guid tenantId, Guid branchId, Guid invoiceId, CancellationToken ct, bool tracking = false)
    {
        var query = tracking ? db.SupplierInvoices.AsQueryable() : db.SupplierInvoices.AsNoTracking();
        var row = await query.SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.BranchId == branchId && x.Id == invoiceId, ct);
        if (row is null) return null;
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.Id == row.SupplierId, ct);
        return supplier is null ? null : (row, supplier.Name);
    }
}
