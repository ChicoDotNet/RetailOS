using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Persistence.Local;

/// <summary>Local branch persistence; caller must supply the authenticated, authorized scope.</summary>
public sealed class LocalStore
{
    private const string EventKind = "inventory.movement.recorded.v1";
    private readonly string path;
    private readonly string connectionString;

    /// <summary>Initializes the local inventory database adapter for the specified file.</summary>
    public LocalStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.path = Path.GetFullPath(path);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = this.path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 30
        }.ToString();
    }

    internal LocalDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<LocalDbContext>().UseSqlite(connectionString).Options);

    /// <summary>Applies local database migrations and initializes storage.</summary>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var db = CreateContext();
        await db.Database.MigrateAsync(ct);
        await db.Database.OpenConnectionAsync(ct);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL;";
        var mode = await command.ExecuteScalarAsync(ct);
        if (!string.Equals(mode as string, "wal", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Local database did not enable WAL.");
    }

    /// <summary>Persists a movement and its outbox event atomically, rejecting conflicting identifiers.</summary>
    public async Task<RecordMovementResult> RecordAsync(BranchScope scope, MovementCommand command, CancellationToken ct = default)
    {
        ValidateScope(scope);
        ArgumentNullException.ThrowIfNull(command);
        if (command.MovementId == Guid.Empty || command.ProductId == Guid.Empty)
            throw new ArgumentException("Movement and product identifiers are required.", nameof(command));
        if (command.Quantity == 0)
            throw new ArgumentOutOfRangeException(nameof(command), "A movement must change stock.");
        var occurred = command.OccurredAtUtc.ToUniversalTime();
        await using var db = CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.Movements.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.MovementId == command.MovementId, ct);
        if (existing is not null)
        {
            return existing.DeviceId == scope.DeviceId && existing.ProductId == command.ProductId
                && existing.Quantity == command.Quantity && existing.OccurredAtUtc == occurred
                ? RecordMovementResult.AlreadyRecorded : RecordMovementResult.Conflict;
        }
        db.Movements.Add(new MovementRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, DeviceId = scope.DeviceId,
            MovementId = command.MovementId, ProductId = command.ProductId, Quantity = command.Quantity, OccurredAtUtc = occurred
        });
        db.Outbox.Add(new OutboxRow
        {
            TenantId = scope.TenantId, BranchId = scope.BranchId, DeviceId = scope.DeviceId,
            MovementId = command.MovementId, Kind = EventKind, OccurredAtUtc = occurred,
            Payload = JsonSerializer.Serialize(new
            {
                schemaVersion = 1, eventId = command.MovementId, tenantId = scope.TenantId,
                branchId = scope.BranchId, deviceId = scope.DeviceId, productId = command.ProductId,
                quantity = command.Quantity, occurredAtUtc = occurred
            })
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return RecordMovementResult.Recorded;
    }

    /// <summary>Finds a recorded movement in the supplied branch scope.</summary>
    public async Task<MovementSnapshot?> GetMovementAsync(BranchScope scope, Guid movementId, CancellationToken ct = default)
    {
        ValidateScope(scope);
        await using var db = CreateContext();
        var row = await db.Movements.AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.MovementId == movementId, ct);
        return row is null ? null : new MovementSnapshot(new BranchScope(row.TenantId, row.BranchId, row.DeviceId),
            new MovementCommand(row.MovementId, row.ProductId, row.Quantity, row.OccurredAtUtc));
    }

    /// <summary>Returns a bounded ordered batch of unacknowledged outbox events.</summary>
    public async Task<IReadOnlyList<PendingEvent>> GetPendingAsync(BranchScope scope, int limit = 100, CancellationToken ct = default)
    {
        ValidateScope(scope);
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        await using var db = CreateContext();
        return await db.Outbox.AsNoTracking().Where(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && !x.Acknowledged)
            .OrderBy(x => x.Sequence).Take(limit)
            .Select(x => new PendingEvent(x.Sequence, x.MovementId, x.TenantId, x.BranchId, x.DeviceId, x.Kind, x.Payload, x.OccurredAtUtc))
            .ToListAsync(ct);
    }

    /// <summary>Marks a scoped outbox event acknowledged without deleting its history.</summary>
    public async Task<bool> AcknowledgeAsync(BranchScope scope, Guid eventId, CancellationToken ct = default)
    {
        ValidateScope(scope);
        await using var db = CreateContext();
        var row = await db.Outbox.SingleOrDefaultAsync(x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId && x.MovementId == eventId, ct);
        if (row is null) return false;
        if (row.Acknowledged) return true;
        row.Acknowledged = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void ValidateScope(BranchScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (scope.TenantId == Guid.Empty || scope.BranchId == Guid.Empty || scope.DeviceId == Guid.Empty)
            throw new ArgumentException("Tenant, branch and device identifiers are required.", nameof(scope));
    }
}
