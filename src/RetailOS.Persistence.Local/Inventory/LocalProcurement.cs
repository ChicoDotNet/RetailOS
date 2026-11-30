using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Catalog;

namespace RetailOS.Persistence.Local.Inventory;

/// <summary>Local branch procurement workflow, separate from stock, liabilities and actual supplier communications.</summary>
public sealed class LocalProcurement(LocalStore store) : IProcurementRepository
{
    private static bool Valid(CatalogActor actor, BranchScope scope) => actor.TenantId == scope.TenantId &&
        actor.UserId != Guid.Empty && scope.TenantId != Guid.Empty && scope.BranchId != Guid.Empty && scope.DeviceId != Guid.Empty;
    private static IQueryable<ProductSupplierRow> Links(LocalDbContext db, BranchScope scope) =>
        db.Set<ProductSupplierRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);
    private static IQueryable<ProcurementRequestRow> Requests(LocalDbContext db, BranchScope scope) =>
        db.Set<ProcurementRequestRow>().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId);
    private static ProductSupplierInfo Info(ProductSupplierRow row, string name) =>
        new(row.ProductId, row.SupplierId, name, row.SupplierSku, row.RecordedBy, row.RecordedAtUtc);
    private static ProcurementCandidate[] Candidates(ProcurementRequestRow row) =>
        JsonSerializer.Deserialize<ProcurementCandidate[]>(row.CandidatesJson) ?? throw new InvalidDataException("Missing procurement candidates.");
    private static ProcurementRequestInfo Info(ProcurementRequestRow r) =>
        new(r.Id, r.ProductId, r.ProductVersion, r.Sku, r.ProductName, r.Quantity, r.PurchaseUnit, r.PurchaseFactorToStock,
            r.ResponseDeadline, r.Purpose, Candidates(r), (ProcurementRequestStatus)r.Status, r.CreatedBy, r.CreatedAtUtc,
            r.ReleasedBy, r.ReleasedAtUtc, r.ReleaseReason, r.CompletedBy, r.CompletedAtUtc, r.CompletionReason);
    /// <inheritdoc/>
    public async Task<InventoryResult<ProductSupplierInfo>> LinkAsync(CatalogActor actor, BranchScope scope, ProductSupplierDraft draft, CancellationToken ct)
    {
        if (!Valid(actor, scope)) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == draft.ProductId && x.Active, ct);
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == draft.SupplierId && x.Active, ct);
        if (product is null || supplier is null) return new(InventoryStatus.NotFound, null);
        if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
        var prior = await Links(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == draft.ProductId && x.SupplierId == draft.SupplierId, ct);
        if (prior is not null) return prior.SupplierSku == draft.SupplierSku
            ? new(InventoryStatus.AlreadyRecorded, Info(prior, supplier.Name)) : new(InventoryStatus.Conflict, null);
        var row = new ProductSupplierRow { TenantId = scope.TenantId, BranchId = scope.BranchId,
            ProductId = draft.ProductId, SupplierId = draft.SupplierId, SupplierSku = draft.SupplierSku,
            RecordedBy = actor.UserId, RecordedAtUtc = DateTimeOffset.UtcNow };
        db.Set<ProductSupplierRow>().Add(row);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row, supplier.Name));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<ProductSupplierInfo>>> ListLinksAsync(BranchScope scope, Guid productId, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        if (!await db.CatalogProducts.AnyAsync(x => x.TenantId == scope.TenantId && x.Id == productId, ct))
            return new(InventoryStatus.NotFound, null);
        var rows = await (from r in Links(db, scope).AsNoTracking()
                          join s in db.Suppliers.AsNoTracking() on new { r.TenantId, Id = r.SupplierId } equals new { s.TenantId, s.Id }
                          where r.ProductId == productId && s.Active select new { Row = r, s.Name }).ToListAsync(ct);
        return new(InventoryStatus.Success, rows.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Row.SupplierId).Select(x => Info(x.Row, x.Name)).ToArray());
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<ProcurementRequestInfo>> CreateAsync(CatalogActor actor, BranchScope scope, ProcurementRequestDraft draft, CancellationToken ct)
    {
        if (!Valid(actor, scope)) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var prior = await Requests(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == draft.Id, ct);
        if (prior is not null)
        {
            if (prior.CreatedBy != actor.UserId || prior.ProductId != draft.ProductId || prior.ProductVersion != draft.ProductVersion ||
                prior.Quantity != draft.Quantity || prior.ResponseDeadline != draft.ResponseDeadline || prior.Purpose != draft.Purpose ||
                !Candidates(prior).Select(x => x.SupplierId).OrderBy(x => x).SequenceEqual(draft.SupplierIds.OrderBy(x => x)))
                return new(InventoryStatus.Conflict, null);
            return new(InventoryStatus.AlreadyRecorded, Info(prior));
        }
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == draft.ProductId && x.Active, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        if (product.Version != draft.ProductVersion) return new(InventoryStatus.VersionConflict, null);
        if ((ProductKind)product.Kind != ProductKind.Stocked) return new(InventoryStatus.Invalid, null);
        var factor = product.PurchaseFactor / product.StockFactor;
        if (factor <= 0) return new(InventoryStatus.Invalid, null);
        var stockQuantity = checked(draft.Quantity * factor);
        if ((QuantityDimension)product.Dimension == QuantityDimension.Piece && stockQuantity * product.StockFactor != decimal.Truncate(stockQuantity * product.StockFactor))
            return new(InventoryStatus.Invalid, null);
        var ids = draft.SupplierIds.ToArray();
        var candidates = await (from r in Links(db, scope).AsNoTracking()
                                join s in db.Suppliers.AsNoTracking() on new { r.TenantId, Id = r.SupplierId } equals new { s.TenantId, s.Id }
                                where r.ProductId == draft.ProductId && s.Active && ids.Contains(r.SupplierId)
                                select new ProcurementCandidate(r.SupplierId, s.Name, r.SupplierSku)).ToListAsync(ct);
        if (candidates.Count != ids.Length) return new(InventoryStatus.NotFound, null);
        var row = new ProcurementRequestRow { TenantId = scope.TenantId, BranchId = scope.BranchId, Id = draft.Id,
            ProductId = draft.ProductId, ProductVersion = draft.ProductVersion, Sku = product.Sku, ProductName = product.Name,
            Quantity = draft.Quantity, PurchaseUnit = product.PurchaseSymbol, PurchaseFactorToStock = factor,
            ResponseDeadline = draft.ResponseDeadline, Purpose = draft.Purpose,
            CandidatesJson = JsonSerializer.Serialize(candidates.OrderBy(x => x.SupplierId).ToArray()),
            Status = (int)ProcurementRequestStatus.Draft, CreatedBy = actor.UserId, CreatedAtUtc = DateTimeOffset.UtcNow };
        db.Set<ProcurementRequestRow>().Add(row);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<ProcurementRequestInfo>> TransitionAsync(CatalogActor actor, BranchScope scope,
        Guid requestId, ProcurementRequestStatus target, string reason, CancellationToken ct)
    {
        if (!Valid(actor, scope)) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await Requests(db, scope).SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (row is null) return new(InventoryStatus.NotFound, null);
        var current = (ProcurementRequestStatus)row.Status;
        if (current == target)
        {
            var same = target == ProcurementRequestStatus.Released
                ? row.ReleasedBy == actor.UserId && row.ReleaseReason == reason
                : row.CompletedBy == actor.UserId && row.CompletionReason == reason;
            return same ? new(InventoryStatus.AlreadyRecorded, Info(row)) : new(InventoryStatus.Conflict, null);
        }
        if (target == ProcurementRequestStatus.Released && current == ProcurementRequestStatus.Draft)
        {
            var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.Id == row.ProductId && x.Active, ct);
            if (product is null) return new(InventoryStatus.NotFound, null);
            if (product.Version != row.ProductVersion) return new(InventoryStatus.VersionConflict, null);
            var ids = Candidates(row).Select(x => x.SupplierId).ToArray();
            if (await db.Suppliers.CountAsync(x => x.TenantId == scope.TenantId && x.Active && ids.Contains(x.Id), ct) != ids.Length)
                return new(InventoryStatus.Conflict, null);
            row.ReleasedBy = actor.UserId; row.ReleasedAtUtc = DateTimeOffset.UtcNow; row.ReleaseReason = reason;
        }
        else if ((target == ProcurementRequestStatus.Closed && current == ProcurementRequestStatus.Released) ||
                 (target == ProcurementRequestStatus.Cancelled && current is ProcurementRequestStatus.Draft or ProcurementRequestStatus.Released))
        {
            row.CompletedBy = actor.UserId; row.CompletedAtUtc = DateTimeOffset.UtcNow; row.CompletionReason = reason;
        }
        else return new(InventoryStatus.Conflict, null);
        row.Status = (int)target;
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Info(row));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<ProcurementRequestInfo>>> ListRequestsAsync(BranchScope scope, Guid productId, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        if (!await db.CatalogProducts.AnyAsync(x => x.TenantId == scope.TenantId && x.Id == productId, ct))
            return new(InventoryStatus.NotFound, null);
        var rows = await Requests(db, scope).AsNoTracking().Where(x => x.ProductId == productId).ToListAsync(ct);
        return new(InventoryStatus.Success, rows.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).Take(500).Select(Info).ToArray());
    }

    private static SupplierOfferInfo Offer(SupplierOfferRow r, string name) =>
        new(r.Id, r.ProductId, r.ProductVersion, r.SupplierId, name, r.Reference, r.UnitCost, r.MinimumQuantity,
            r.ValidFrom, r.ValidUntil, r.LeadDays, r.PurchaseUnit, r.PurchaseFactorToStock, r.WithdrawalReason, r.WithdrawnBy, r.WithdrawnAtUtc);

    /// <inheritdoc/>
    public async Task<InventoryResult<SupplierOfferInfo>> AttachOfferAsync(CatalogActor actor, BranchScope scope,
        Guid requestId, Guid offerId, CancellationToken ct)
    {
        if (!Valid(actor, scope)) return new(InventoryStatus.Invalid, null);
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var request = await Requests(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        var offer = await db.Set<SupplierOfferRow>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.Id == offerId, ct);
        if (request is null || offer is null) return new(InventoryStatus.NotFound, null);
        var prior = await db.Set<RequestOfferRow>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.OfferId == offerId, ct);
        var supplier = await db.Suppliers.AsNoTracking().SingleAsync(x => x.TenantId == scope.TenantId && x.Id == offer.SupplierId, ct);
        if (prior is not null) return prior.RequestId == requestId && prior.RecordedBy == actor.UserId
            ? new(InventoryStatus.AlreadyRecorded, Offer(offer, supplier.Name)) : new(InventoryStatus.Conflict, null);
        if ((ProcurementRequestStatus)request.Status != ProcurementRequestStatus.Released ||
            offer.ProductId != request.ProductId || offer.ProductVersion != request.ProductVersion ||
            offer.PurchaseUnit != request.PurchaseUnit || offer.PurchaseFactorToStock != request.PurchaseFactorToStock ||
            offer.WithdrawnAtUtc is not null || !supplier.Active || !Candidates(request).Any(x => x.SupplierId == offer.SupplierId))
            return new(InventoryStatus.Conflict, null);
        db.Set<RequestOfferRow>().Add(new() { TenantId = scope.TenantId, BranchId = scope.BranchId, OfferId = offerId,
            RequestId = requestId, RecordedBy = actor.UserId, RecordedAtUtc = DateTimeOffset.UtcNow });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return new(InventoryStatus.Conflict, null); }
        return new(InventoryStatus.Success, Offer(offer, supplier.Name));
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<SupplierOfferInfo>>> CompareRepliesAsync(BranchScope scope,
        Guid requestId, DateOnly date, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var request = await Requests(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (request is null) return new(InventoryStatus.NotFound, null);
        if ((ProcurementRequestStatus)request.Status != ProcurementRequestStatus.Released) return new(InventoryStatus.Conflict, null);
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.Id == request.ProductId && x.Active, ct);
        if (product is null) return new(InventoryStatus.NotFound, null);
        if (product.Version != request.ProductVersion) return new(InventoryStatus.VersionConflict, null);
        var rows = await (from a in db.Set<RequestOfferRow>().AsNoTracking()
                          join o in db.Set<SupplierOfferRow>().AsNoTracking()
                            on new { a.TenantId, a.BranchId, Id = a.OfferId } equals new { o.TenantId, o.BranchId, o.Id }
                          join s in db.Suppliers.AsNoTracking()
                            on new { o.TenantId, Id = o.SupplierId } equals new { s.TenantId, s.Id }
                          where a.TenantId == scope.TenantId && a.BranchId == scope.BranchId && a.RequestId == requestId &&
                            o.WithdrawnAtUtc == null && o.ValidFrom <= date && o.ValidUntil >= date && s.Active
                          select new { Row = o, s.Name }).ToListAsync(ct);
        var eligible = rows.Where(x => x.Row.MinimumQuantity <= request.Quantity)
            .Select(x => Offer(x.Row, x.Name)).OrderBy(x => x.UnitCost).ThenBy(x => x.LeadDays).ThenBy(x => x.Id);
        return new(InventoryStatus.Success, eligible.GroupBy(x => x.SupplierId).Select(x => x.First())
            .OrderBy(x => x.UnitCost).ThenBy(x => x.LeadDays).ThenBy(x => x.SupplierId).ToArray());
    }

    /// <inheritdoc/>
    public async Task<InventoryResult<IReadOnlyList<ProcurementReplyInfo>>> ListRepliesAsync(BranchScope scope, Guid requestId, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        if (!await Requests(db, scope).AnyAsync(x => x.Id == requestId, ct))
            return new(InventoryStatus.NotFound, null);
        var rows = await (from a in db.Set<RequestOfferRow>().AsNoTracking()
                          join o in db.Set<SupplierOfferRow>().AsNoTracking()
                            on new { a.TenantId, a.BranchId, Id = a.OfferId } equals new { o.TenantId, o.BranchId, o.Id }
                          join s in db.Suppliers.AsNoTracking()
                            on new { o.TenantId, Id = o.SupplierId } equals new { s.TenantId, s.Id }
                          where a.TenantId == scope.TenantId && a.BranchId == scope.BranchId && a.RequestId == requestId
                          select new { Offer = o, s.Name, a.RecordedBy, a.RecordedAtUtc }).ToListAsync(ct);
        return new(InventoryStatus.Success, rows.OrderByDescending(x => x.RecordedAtUtc).ThenBy(x => x.Offer.Id)
            .Select(x => new ProcurementReplyInfo(Offer(x.Offer, x.Name), x.RecordedBy, x.RecordedAtUtc)).ToArray());
    }
}
