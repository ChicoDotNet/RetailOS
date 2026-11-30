using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Contracts.Inventory;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Backup;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalBackupTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-backup-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic backup owner passphrase";
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Verifies: Backup Retains Identity Movement And Outbox And Detects Tampering.</summary>
    [TestMethod]
    public async Task BackupRetainsIdentityMovementAndOutboxAndDetectsTampering()
    {
        var data = Path.Combine(folder, "data");
        var identity = new LocalIdentityStore(Path.Combine(data, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var session = (await identity.LoginAsync("owner", Password)).Session!;
        var scope = session.Installation.Scope;
        var store = new LocalStore(Path.Combine(data, "store.db"));
        await store.InitializeAsync();
        var movement = new MovementCommand(Guid.NewGuid(), Guid.NewGuid(), .75m, DateTimeOffset.UtcNow);
        await store.RecordAsync(scope, movement);
        identity.Logout(session.Token);
        var destination = Path.Combine(folder, "snapshot");
        var manifest = LocalBackup.CreateOffline(data, destination);
        Assert.AreEqual(2, manifest.Files.Count);
        Assert.IsTrue(LocalBackup.Verify(destination));
        Assert.ThrowsException<IOException>(() => LocalBackup.CreateOffline(data, destination));
        var copy = Path.Combine(folder, "recovery-test");
        Directory.CreateDirectory(copy);
        foreach (var file in manifest.Files)
            File.Copy(Path.Combine(destination, file.Name), Path.Combine(copy, file.Name));
        var restoredIdentity = new LocalIdentityStore(Path.Combine(copy, "identity.db"));
        await restoredIdentity.InitializeAsync();
        var login = (await restoredIdentity.LoginAsync("owner", Password)).Session!;
        Assert.AreEqual(scope, login.Installation.Scope);
        var restored = new LocalStore(Path.Combine(copy, "store.db"));
        await restored.InitializeAsync();
        Assert.AreEqual(movement, (await restored.GetMovementAsync(scope, movement.MovementId))!.Movement);
        Assert.AreEqual(movement.MovementId, (await restored.GetPendingAsync(scope)).Single().EventId);
        File.AppendAllText(Path.Combine(destination, "store.db"), "tampered");
        Assert.IsFalse(LocalBackup.Verify(destination));
    }

    /// <summary>Verifies: Missing Databases And Nested Destination Do Not Publish Backup.</summary>
    [TestMethod]
    public void MissingDatabasesAndNestedDestinationDoNotPublishBackup()
    {
        var data = Path.Combine(folder, "data");
        Directory.CreateDirectory(data);
        var destination = Path.Combine(folder, "snapshot");
        Assert.ThrowsException<FileNotFoundException>(() => LocalBackup.CreateOffline(data, destination));
        Assert.IsFalse(Directory.Exists(destination));
        Assert.ThrowsException<ArgumentException>(() => LocalBackup.CreateOffline(data, Path.Combine(data, "snapshot")));
        Assert.IsFalse(Directory.Exists(Path.Combine(data, "snapshot")));
    }
}
