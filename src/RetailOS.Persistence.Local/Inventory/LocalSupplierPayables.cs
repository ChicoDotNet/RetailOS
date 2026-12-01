using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Persistence.Local.Inventory;

/// <summary>Branch-scoped immutable net payable and external-payment ledger. Never writes inventory or drawer movements.</summary>
public sealed class LocalSupplierPayables(LocalStore store) : ISupplierPayableRepository
{
    private static void ValidateScope(CatalogActor actor, BranchScope scope)
    {
        if (actor.TenantId != scope.TenantId || actor.UserId == Guid.Empty ||
            scope.TenantId == Guid.Empty || scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty)
            throw new ArgumentException("Authenticated branch and actor required.");
    }
    private static IQueryable<SupplierPayableRow> Scoped(LocalDbContext db, BranchScope scope) =>
        db.Set<SupplierPayableRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);
    private static IQueryable<SupplierPaymentRow> Payments(LocalDbContext db, BranchScope scope) =>
        db.Set<SupplierPaymentRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);

    private static IQueryable<SupplierCreditRow> Credits(LocalDbContext db, BranchScope scope) =>
        db.Set<SupplierCreditRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);

    private static IQueryable<SupplierPayableReceiptRow> Allocations(LocalDbContext db, BranchScope scope) =>
        db.Set<SupplierPayableReceiptRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierPayableInfo>> RecordAsync(CatalogActor actor, BranchScope scope, SupplierPayableDraft draft, CancellationToken ct)
    {
        ValidateScope(actor, scope);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ids = new[] { draft.ReceiptId }.Concat(draft.AdditionalReceiptIds ?? []).ToArray();
        if (ids.Length > 50 || ids.Any(x => x == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            return new(InventoryStatus.Invalid, null);
        var prior = await Scoped(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.Id, ct);
        if (prior is not null)
        {
            if (prior.RecordedBy != actor.UserId || prior.ReceiptId != draft.ReceiptId || prior.Reference != draft.Reference ||
                prior.IssueDate != draft.IssueDate || prior.DueDate != draft.DueDate || prior.NetAmount != draft.NetAmount)
                return new(InventoryStatus.Conflict, null);
            var allocated = await Allocations(db, scope).Where(x => x.PayableId == prior.Id).Select(x => x.ReceiptId).ToListAsync(ct);
            if (!allocated.ToHashSet().SetEquals(ids)) return new(InventoryStatus.Conflict, null);
            return new(InventoryStatus.AlreadyRecorded, await InfoAsync(db, scope, prior, ct));
        }
        var receipts = await (from r in db.PurchaseReceipts.AsNoTracking()
                              join o in db.PurchaseOrders.AsNoTracking()
                              on new { r.TenantId, r.BranchId, Id = r.OrderId } equals new { o.TenantId, o.BranchId, o.Id }
                              where r.TenantId == scope.TenantId && r.BranchId == scope.BranchId && ids.Contains(r.ReceiptId)
                              select new { r.ReceiptId, o.SupplierId }).ToListAsync(ct);
        if (receipts.Count != ids.Length) return new(InventoryStatus.NotFound, null);
        var supplierId = receipts[0].SupplierId;
        if (receipts.Any(x => x.SupplierId != supplierId) ||
            await Allocations(db, scope).AnyAsync(x => ids.Contains(x.ReceiptId), ct) ||
            await db.Set<SupplierPayableRow>().AnyAsync(x => x.TenantId == scope.TenantId &&
                x.SupplierId == supplierId && x.Reference == draft.Reference, ct))
            return new(InventoryStatus.Conflict, null);
        var amounts = await (from r in db.PurchaseReceiptLines.AsNoTracking()
                             join o in db.PurchaseOrderLines.AsNoTracking()
                             on new { r.TenantId, r.BranchId, r.OrderId, LineId = r.OrderLineId }
                             equals new { o.TenantId, o.BranchId, o.OrderId, o.LineId }
                             where r.TenantId == scope.TenantId && r.BranchId == scope.BranchId && ids.Contains(r.ReceiptId)
                             select new { r.ReceiptId, r.PurchaseQuantity, o.UnitCostPerPurchaseUnit }).ToListAsync(ct);
        decimal net;
        try
        {
            if (amounts.Select(x => x.ReceiptId).Distinct().Count() != ids.Length)
                return new(InventoryStatus.Conflict, null);
            net = amounts.GroupBy(x => x.ReceiptId).Sum(g =>
                decimal.Round(g.Sum(x => x.PurchaseQuantity * x.UnitCostPerPurchaseUnit), 2, MidpointRounding.AwayFromZero));
        }
        catch (OverflowException) { return new(InventoryStatus.Invalid, null); }
        if (net <= 0m || net != draft.NetAmount) return new(InventoryStatus.Conflict, null);
        var row = new SupplierPayableRow { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = draft.Id,
            ReceiptId = draft.ReceiptId, SupplierId = supplierId, Reference = draft.Reference,
            IssueDate = draft.IssueDate, DueDate = draft.DueDate, NetAmount = draft.NetAmount,
            RecordedBy = actor.UserId, RecordedAtUtc = DateTimeOffset.UtcNow };
        db.Set<SupplierPayableRow>().Add(row);
        db.Set<SupplierPayableReceiptRow>().AddRange(ids.Select(id => new SupplierPayableReceiptRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, ReceiptId = id, PayableId = row.Id
        }));
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, await InfoAsync(db, scope, row, ct));
    }
    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierPayableInfo>> PayAsync(CatalogActor actor, BranchScope scope, SupplierPaymentDraft draft, CancellationToken ct)
    {
        ValidateScope(actor, scope);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await Scoped(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.PayableId, ct);
        if (row is null) return new(InventoryStatus.NotFound, null);
        var prior = await Payments(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.Id, ct);
        if (prior is not null)
        {
            if (prior.RecordedBy != actor.UserId || prior.PayableId != draft.PayableId || prior.Amount != draft.Amount ||
                prior.PaidOn != draft.PaidOn || prior.Method != draft.Method || prior.Reference != draft.Reference)
                return new(InventoryStatus.Conflict, null);
            return new(InventoryStatus.AlreadyRecorded, await InfoAsync(db, scope, row, ct));
        }
        if (draft.PaidOn < row.IssueDate) return new(InventoryStatus.Invalid, null);
        if (await Payments(db, scope).AnyAsync(x => x.PayableId == row.Id && x.Reference == draft.Reference, ct))
            return new(InventoryStatus.Conflict, null);
        var amounts = await Payments(db, scope).Where(x => x.PayableId == row.Id).Select(x => x.Amount).ToListAsync(ct);
        var credits = await Credits(db, scope).Where(x => x.PayableId == row.Id).Select(x => x.Amount).ToListAsync(ct);
        if (draft.Amount > row.NetAmount - amounts.Sum() - credits.Sum()) return new(InventoryStatus.Conflict, null);
        db.Set<SupplierPaymentRow>().Add(new SupplierPaymentRow { TenantId = scope.TenantId, BranchId = scope.BranchId,
            Id = draft.Id, PayableId = row.Id, Amount = draft.Amount, PaidOn = draft.PaidOn, Method = draft.Method,
            Reference = draft.Reference, RecordedBy = actor.UserId, RecordedAtUtc = DateTimeOffset.UtcNow });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, await InfoAsync(db, scope, row, ct));
    }
    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierPayableInfo>> CreditAsync(CatalogActor actor, BranchScope scope, SupplierCreditDraft draft, CancellationToken ct)
    {
        ValidateScope(actor, scope);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await Scoped(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.PayableId, ct);
        if (row is null) return new(InventoryStatus.NotFound, null);
        var prior = await Credits(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.Id, ct);
        if (prior is not null)
        {
            if (prior.RecordedBy != actor.UserId || prior.PayableId != draft.PayableId || prior.ReturnId != draft.ReturnId ||
                prior.Amount != draft.Amount || prior.IssueDate != draft.IssueDate || prior.Reference != draft.Reference)
                return new(InventoryStatus.Conflict, null);
            return new(InventoryStatus.AlreadyRecorded, await InfoAsync(db, scope, row, ct));
        }
        var returned = await db.Set<SupplierReturnRow>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.Id == draft.ReturnId, ct);
        if (returned is null) return new(InventoryStatus.NotFound, null);
        if (!await Allocations(db, scope).AnyAsync(x => x.PayableId == row.Id && x.ReceiptId == returned.ReceiptId, ct) ||
            returned.NetAmount != draft.Amount ||
            await Credits(db, scope).AnyAsync(x => x.ReturnId == returned.Id, ct) ||
            await db.Set<SupplierCreditRow>().AnyAsync(x => x.TenantId == scope.TenantId &&
                x.SupplierId == row.SupplierId && x.Reference == draft.Reference, ct))
            return new(InventoryStatus.Conflict, null);
        if (draft.IssueDate < row.IssueDate) return new(InventoryStatus.Invalid, null);
        var amounts = await Payments(db, scope).Where(x => x.PayableId == row.Id).Select(x => x.Amount).ToListAsync(ct);
        var credits = await Credits(db, scope).Where(x => x.PayableId == row.Id).Select(x => x.Amount).ToListAsync(ct);
        if (draft.Amount > row.NetAmount - amounts.Sum() - credits.Sum()) return new(InventoryStatus.Conflict, null);
        db.Set<SupplierCreditRow>().Add(new() { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = draft.Id,
            PayableId = row.Id, ReturnId = returned.Id, SupplierId = row.SupplierId, Reference = draft.Reference,
            IssueDate = draft.IssueDate, Amount = draft.Amount, RecordedBy = actor.UserId, RecordedAtUtc = DateTimeOffset.UtcNow });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, await InfoAsync(db, scope, row, ct));
    }
    /// <inheritdoc/>
    public async Task<IReadOnlyList<SupplierPayableInfo>> ListAsync(BranchScope scope, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var rows = await Scoped(db, scope).AsNoTracking().ToListAsync(ct);
        var result = new List<SupplierPayableInfo>();
        foreach (var row in rows.OrderBy(x => x.DueDate).ThenBy(x => x.Id))
            result.Add(await InfoAsync(db, scope, row, ct));
        return result;
    }
    private static async Task<SupplierPayableInfo> InfoAsync(LocalDbContext db, BranchScope scope, SupplierPayableRow row, CancellationToken ct)
    {
        var receipt = await db.PurchaseReceipts.AsNoTracking().SingleAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.ReceiptId == row.ReceiptId, ct);
        var supplier = await db.Suppliers.AsNoTracking().SingleAsync(x => x.TenantId == scope.TenantId && x.Id == row.SupplierId, ct);
        var payments = await Payments(db, scope).AsNoTracking().Where(x => x.PayableId == row.Id).ToListAsync(ct);
        var credits = await Credits(db, scope).AsNoTracking().Where(x => x.PayableId == row.Id).ToListAsync(ct);
        var allocated = await Allocations(db, scope).AsNoTracking().Where(x => x.PayableId == row.Id).Select(x => x.ReceiptId).ToListAsync(ct);
        return new(row.Id, row.ReceiptId, receipt.OrderId, row.SupplierId, supplier.Name, row.Reference,
            row.IssueDate, row.DueDate, row.NetAmount, payments.OrderBy(x => x.RecordedAtUtc).ThenBy(x => x.Id)
            .Select(x => new SupplierPaymentInfo(x.Id, x.Amount, x.PaidOn, x.Method, x.Reference, x.RecordedBy)).ToArray(),
            credits.OrderBy(x => x.RecordedAtUtc).ThenBy(x => x.Id)
            .Select(x => new SupplierCreditInfo(x.Id, x.ReturnId, x.Reference, x.IssueDate, x.Amount, x.RecordedBy)).ToArray(), allocated.OrderBy(x => x).ToArray());
    }
}
