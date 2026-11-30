using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalStoreTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-" + Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(folder, "store.db");
    private readonly BranchScope scope = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
    private readonly MovementCommand movement = new(Guid.NewGuid(), Guid.NewGuid(), 0.750m, new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Removes temporary test data.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Verifies: Migration Enables Wal And Persists Atomic Movement And Outbox Across Restart.</summary>
    [TestMethod]
    public async Task MigrationEnablesWalAndPersistsAtomicMovementAndOutboxAcrossRestart()
    {
        var first = new LocalStore(DbPath);
        await first.InitializeAsync();
        Assert.AreEqual(RecordMovementResult.Recorded, await first.RecordAsync(scope, movement));
        var reopened = new LocalStore(DbPath);
        await reopened.InitializeAsync();
        var snapshot = await reopened.GetMovementAsync(scope, movement.MovementId);
        Assert.IsNotNull(snapshot);
        Assert.AreEqual(movement, snapshot.Movement);
        var pending = await reopened.GetPendingAsync(scope);
        Assert.AreEqual(1, pending.Count);
        Assert.AreEqual(movement.MovementId, pending[0].EventId);
        Assert.AreEqual("inventory.movement.recorded.v1", pending[0].Kind);
        using var document = System.Text.Json.JsonDocument.Parse(pending[0].Payload);
        Assert.AreEqual(.750m, document.RootElement.GetProperty("quantity").GetDecimal());
        Assert.AreEqual(scope.TenantId, document.RootElement.GetProperty("tenantId").GetGuid());
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        await connection.OpenAsync();
        await using var sql = connection.CreateCommand();
        sql.CommandText = "PRAGMA journal_mode;";
        Assert.AreEqual("wal", (string?)await sql.ExecuteScalarAsync());
        sql.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory WHERE MigrationId='20261129000000_InitialLocalStore';";
        Assert.AreEqual(1L, (long)(await sql.ExecuteScalarAsync())!);
    }

    /// <summary>Verifies: Catalog Migration Preserves Existing I05 Movement And Outbox.</summary>
    [TestMethod]
    public async Task CatalogMigrationPreservesExistingI05MovementAndOutbox()
    {
        Directory.CreateDirectory(folder);
        var options = new DbContextOptionsBuilder<LocalDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false, ForeignKeys = true }.ToString())
            .Options;
        await using (var previous = new LocalDbContext(options))
            await previous.GetService<IMigrator>().MigrateAsync("20261129000000_InitialLocalStore");

        var store = new LocalStore(DbPath);
        Assert.AreEqual(RecordMovementResult.Recorded, await store.RecordAsync(scope, movement));
        await store.InitializeAsync();
        Assert.AreEqual(movement, (await store.GetMovementAsync(scope, movement.MovementId))!.Movement);
        Assert.AreEqual(movement.MovementId, (await store.GetPendingAsync(scope)).Single().EventId);
        await using var current = new LocalDbContext(options);
        CollectionAssert.Contains((await current.Database.GetAppliedMigrationsAsync()).ToList(), "20261129010000_AddCatalog");
    }

    /// <summary>Verifies: Idempotency Conflict And Tenant Branch Isolation.</summary>
    [TestMethod]
    public async Task IdempotencyConflictAndTenantBranchIsolation()
    {
        var store = new LocalStore(DbPath); await store.InitializeAsync();
        Assert.AreEqual(RecordMovementResult.Recorded, await store.RecordAsync(scope, movement));
        Assert.AreEqual(RecordMovementResult.AlreadyRecorded, await store.RecordAsync(scope, movement));
        Assert.AreEqual(RecordMovementResult.Conflict, await store.RecordAsync(scope, movement with { Quantity = 1m }));
        Assert.AreEqual(1, (await store.GetPendingAsync(scope)).Count);
        var other = scope with { TenantId = Guid.NewGuid() };
        Assert.IsNull(await store.GetMovementAsync(other, movement.MovementId));
        Assert.AreEqual(0, (await store.GetPendingAsync(other)).Count);
        Assert.IsFalse(await store.AcknowledgeAsync(other, movement.MovementId));
        var branch = scope with { BranchId = Guid.NewGuid() };
        Assert.IsNull(await store.GetMovementAsync(branch, movement.MovementId));
        Assert.AreEqual(0, (await store.GetPendingAsync(branch)).Count);
        Assert.IsTrue(await store.AcknowledgeAsync(scope, movement.MovementId));
        Assert.IsTrue(await store.AcknowledgeAsync(scope, movement.MovementId));
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
        Assert.IsNotNull(await store.GetMovementAsync(scope, movement.MovementId));
        Assert.IsFalse(await store.AcknowledgeAsync(scope, Guid.NewGuid()));
    }

    /// <summary>Verifies: Outbox Failure Rolls Back Movement.</summary>
    [TestMethod]
    public async Task OutboxFailureRollsBackMovement()
    {
        var store = new LocalStore(DbPath); await store.InitializeAsync();
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        await connection.OpenAsync();
        await using var sql = connection.CreateCommand();
        sql.CommandText = "CREATE TRIGGER reject_outbox BEFORE INSERT ON Outbox BEGIN SELECT RAISE(ABORT, 'fault injection'); END;";
        await sql.ExecuteNonQueryAsync();
        await Assert.ThrowsExceptionAsync<DbUpdateException>(() => store.RecordAsync(scope, movement));
        Assert.IsNull(await store.GetMovementAsync(scope, movement.MovementId));
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
        sql.CommandText = "DROP TRIGGER reject_outbox;";
        await sql.ExecuteNonQueryAsync();
        Assert.AreEqual(RecordMovementResult.Recorded, await store.RecordAsync(scope, movement));
    }

    /// <summary>Verifies: Invalid Scope Quantity Or Limit Is Rejected.</summary>
    [TestMethod]
    public async Task InvalidScopeQuantityOrLimitIsRejected()
    {
        var store = new LocalStore(DbPath); await store.InitializeAsync();
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => store.RecordAsync(scope with { TenantId = Guid.Empty }, movement));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => store.RecordAsync(scope, movement with { Quantity = 0 }));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => store.GetPendingAsync(scope, 0));
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Verifies: Pending Events Are Ordered By Local Sequence And Bounded.</summary>
    [TestMethod]
    public async Task PendingEventsAreOrderedByLocalSequenceAndBounded()
    {
        var store = new LocalStore(DbPath); await store.InitializeAsync();
        var later = movement with { MovementId = Guid.NewGuid(), OccurredAtUtc = movement.OccurredAtUtc.AddDays(-1) };
        await store.RecordAsync(scope, movement);
        await store.RecordAsync(scope, later);
        var one = await store.GetPendingAsync(scope, 1);
        Assert.AreEqual(1, one.Count);
        Assert.AreEqual(movement.MovementId, one[0].EventId);
        await store.AcknowledgeAsync(scope, movement.MovementId);
        Assert.AreEqual(later.MovementId, (await store.GetPendingAsync(scope, 1))[0].EventId);
    }
}
