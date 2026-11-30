using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Sales;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Sales;

namespace RetailOS.Persistence.Local.Sales;

public sealed class LocalCashShifts(LocalStore store) : ICashShiftRepository, IRegisterOverviewRepository
{
    private static IQueryable<CashShiftRow> Scoped(LocalDbContext db, BranchScope scope) => db.CashShifts.Where(x =>
        x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.DeviceId == scope.DeviceId);
    private static CashShiftInfo Info(CashShiftRow row)
    {
        var cut = CashDrawerSummary.Close(row.OpeningFloat, row.CashSales, row.CashRefunds, row.CashIn, row.CashOut, row.Counted ?? 0);
        return new(row.Id, row.ActorId, row.OpenedAtUtc, row.ClosedAtUtc, row.OpeningFloat, row.CashIn, row.CashOut,
            row.CashSales, row.CashRefunds, cut.Expected, row.Counted, row.Counted is null ? null : cut.Difference);
    }
    private static CashShiftResult Result(CashShiftStatus status, CashShiftRow? row = null) => new(status, row is null ? null : Info(row));
    private static async Task<CashShiftResult> SaveAsync(LocalDbContext db, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx,
        CashShiftRow row, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { return Result(CashShiftStatus.Conflict); }
        return Result(CashShiftStatus.Success, row);
    }
    /// <inheritdoc/>
    public async Task<IReadOnlyList<RegisterCashOverview>> OpenShiftsAsync(BranchScope scope, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var rows = await db.CashShifts.AsNoTracking().Where(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.ClosedAtUtc == null).ToListAsync(ct);
        return rows.OrderBy(x => x.DeviceId).Select(x => new RegisterCashOverview(x.DeviceId, Info(x))).ToArray();
    }

    /// <inheritdoc/>
    public async Task<CashShiftResult> OpenAsync(BranchScope scope, Guid actor, Guid id, decimal opening, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await Scoped(db, scope).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (existing is not null) return existing.ActorId != actor ? Result(CashShiftStatus.Denied)
            : existing.OpeningFloat == opening ? Result(CashShiftStatus.AlreadyRecorded, existing) : Result(CashShiftStatus.Conflict);
        if (await Scoped(db, scope).AnyAsync(x => x.ClosedAtUtc == null, ct)) return Result(CashShiftStatus.Conflict);
        var row = new CashShiftRow { TenantId = scope.TenantId, BranchId = scope.BranchId, DeviceId = scope.DeviceId,
            Id = id, ActorId = actor, OpeningFloat = opening, OpenedAtUtc = DateTimeOffset.UtcNow, Version = 1 };
        db.CashShifts.Add(row);
        return await SaveAsync(db, tx, row, ct);
    }
    /// <inheritdoc/>
    public async Task<CashShiftResult> CurrentAsync(BranchScope scope, Guid actor, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        var row = await Scoped(db, scope).AsNoTracking().SingleOrDefaultAsync(x => x.ClosedAtUtc == null, ct);
        return row is null ? Result(CashShiftStatus.NotFound) : row.ActorId != actor ? Result(CashShiftStatus.Denied) : Result(CashShiftStatus.Success, row);
    }
    /// <inheritdoc/>
    public async Task<CashShiftResult> MoveAsync(BranchScope scope, Guid actor, DrawerMovementCommand command, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await Scoped(db, scope).SingleOrDefaultAsync(x => x.Id == command.ShiftId, ct);
        if (row is null) return Result(CashShiftStatus.NotFound);
        if (row.ActorId != actor) return Result(CashShiftStatus.Denied);
        var existing = await db.DrawerMovements.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == scope.TenantId &&
            x.BranchId == scope.BranchId && x.DeviceId == scope.DeviceId && x.Id == command.Id, ct);
        if (existing is not null) return existing.ShiftId == command.ShiftId && existing.ActorId == actor &&
            existing.Delta == command.Delta && existing.Reason == command.Reason
            ? Result(CashShiftStatus.AlreadyRecorded, row) : Result(CashShiftStatus.Conflict);
        if (row.ClosedAtUtc is not null) return Result(CashShiftStatus.Conflict);
        if (checked(Info(row).Expected + command.Delta) < 0) return Result(CashShiftStatus.InsufficientCash);
        if (command.Delta > 0) row.CashIn = checked(row.CashIn + command.Delta);
        else row.CashOut = checked(row.CashOut - command.Delta);
        row.Version = checked(row.Version + 1);
        db.DrawerMovements.Add(new DrawerMovementRow { TenantId = scope.TenantId, BranchId = scope.BranchId, DeviceId = scope.DeviceId,
            Id = command.Id, ShiftId = row.Id, ActorId = actor, Delta = command.Delta, Reason = command.Reason, OccurredAtUtc = DateTimeOffset.UtcNow });
        return await SaveAsync(db, tx, row, ct);
    }
    /// <inheritdoc/>
    public async Task<CashShiftResult> CloseAsync(BranchScope scope, Guid actor, Guid id, decimal counted, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await Scoped(db, scope).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Result(CashShiftStatus.NotFound);
        if (row.ActorId != actor) return Result(CashShiftStatus.Denied);
        if (row.ClosedAtUtc is not null) return row.Counted == counted ? Result(CashShiftStatus.AlreadyRecorded, row) : Result(CashShiftStatus.Conflict);
        row.Counted = counted;
        row.ClosedAtUtc = DateTimeOffset.UtcNow;
        row.Version = checked(row.Version + 1);
        return await SaveAsync(db, tx, row, ct);
    }
}
