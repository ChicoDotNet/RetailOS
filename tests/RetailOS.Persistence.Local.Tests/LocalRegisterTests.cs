using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Identity;
using RetailOS.Application.Sales;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Sales;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalRegisterTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-register-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic register passphrase";

    /// <summary>Removes synthetic databases after each test.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Verifies register creation is owner-only and login binds sessions to persisted register identity.</summary>
    [TestMethod]
    public async Task RegistersPersistAndAreAuthorized()
    {
        var path = Path.Combine(folder, "identity.db");
        var identity = new LocalIdentityStore(path);
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!;
        Assert.AreEqual(owner.Installation.Scope.DeviceId, (await identity.ListRegistersAsync(owner.Token)).Single().Id);
        Assert.IsTrue(await identity.CreateUserAsync(owner.Token, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.IsNull(await identity.CreateRegisterAsync(cashier.Token, "CAJA-02", "Segunda caja"));
        Assert.IsNull(await identity.CreateRegisterAsync("invalid", "CAJA-02", "Segunda caja"));
        var second = await identity.CreateRegisterAsync(owner.Token, "caja-02", "Segunda caja");
        Assert.IsNotNull(second);
        Assert.IsNull(await identity.CreateRegisterAsync(owner.Token, "CAJA-02", "Duplicada"));
        var reopened = new LocalIdentityStore(path);
        await reopened.InitializeAsync();
        var logged = (await reopened.LoginAtRegisterAsync("cashier", Password, "CAJA-02")).Session!;
        Assert.AreEqual(second.Id, logged.Installation.Scope.DeviceId);
        Assert.AreEqual(owner.Installation.Scope.TenantId, logged.Installation.Scope.TenantId);
        Assert.AreEqual(owner.Installation.Scope.BranchId, logged.Installation.Scope.BranchId);
        Assert.IsNotNull(await reopened.AuthorizeAsync(logged.Token, LocalPermission.Checkout));
        Assert.AreEqual(LoginStatus.Rejected, (await reopened.LoginAtRegisterAsync("cashier", Password, "UNKNOWN")).Status);
    }

    /// <summary>Verifies independent cash shifts and drawer balances in two registers on the same local branch database.</summary>
    [TestMethod]
    public async Task TwoRegistersKeepSeparateShifts()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var first = (await identity.LoginAsync("owner", Password)).Session!;
        var second = await identity.CreateRegisterAsync(first.Token, "CAJA-02", "Segunda");
        Assert.IsNotNull(second);
        var next = (await identity.LoginAtRegisterAsync("owner", Password, "CAJA-02")).Session!;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var shifts = new CashShiftService(identity, new LocalCashShifts(store));
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.AreEqual(CashShiftStatus.Success, (await shifts.OpenAsync(first.Token, a, 100)).Status);
        Assert.AreEqual(CashShiftStatus.Success, (await shifts.OpenAsync(next.Token, b, 200)).Status);
        Assert.AreEqual(CashShiftStatus.NotFound, (await shifts.CloseAsync(next.Token, a, 100)).Status);
        Assert.AreEqual(CashShiftStatus.Success, (await shifts.MoveAsync(first.Token, new(Guid.NewGuid(), a, 50, "Entrada"))).Status);
        Assert.AreEqual(150m, (await shifts.CurrentAsync(first.Token)).Value!.Expected);
        Assert.AreEqual(200m, (await shifts.CurrentAsync(next.Token)).Value!.Expected);
        var overview = new RegisterOverviewService(identity, new LocalCashShifts(store));
        Assert.AreEqual(350m, (await overview.ReadAsync(first.Token))!.Sum(x => x.Shift.Expected));
        Assert.IsTrue(await identity.CreateUserAsync(first.Token, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.IsNull(await overview.ReadAsync(cashier.Token));
        Assert.AreEqual(CashShiftStatus.Success, (await shifts.CloseAsync(first.Token, a, 150)).Status);
        Assert.AreEqual(b, (await shifts.CurrentAsync(next.Token)).Value!.Id);
        Assert.AreEqual(1, (await overview.ReadAsync(first.Token))!.Count);
    }

    /// <summary>Replays the schema-v1 upgrade while preserving the original device, users and default cash shift.</summary>
    [TestMethod]
    public async Task IdentityV1MigrationPreservesPrimaryRegisterAndOpenShift()
    {
        var path = Path.Combine(folder, "identity.db");
        var identity = new LocalIdentityStore(path);
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var shifts = new CashShiftService(identity, new LocalCashShifts(store));
        var shift = Guid.NewGuid();
        Assert.AreEqual(CashShiftStatus.Success, (await shifts.OpenAsync(owner.Token, shift, 175)).Status);
        // Reconstruct the previous schema shape without altering original installation or user rows.
        await using (var db = new Microsoft.Data.Sqlite.SqliteConnection(
            new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            await db.OpenAsync();
            await using var cmd = db.CreateCommand();
            cmd.CommandText = "DROP TABLE TerminalPairings; DROP TABLE LocalTerminals; DROP TABLE LocalRegisters; PRAGMA user_version=1;";
            await cmd.ExecuteNonQueryAsync();
        }
        var reopened = new LocalIdentityStore(path);
        await reopened.InitializeAsync();
        var current = (await reopened.LoginAtRegisterAsync("owner", Password, "CAJA-01")).Session!;
        Assert.AreEqual(owner.Installation, current.Installation);
        Assert.AreEqual(owner.UserId, current.UserId);
        var recovered = await new CashShiftService(reopened, new LocalCashShifts(store)).CurrentAsync(current.Token);
        Assert.AreEqual(shift, recovered.Value!.Id);
        Assert.AreEqual(175m, recovered.Value.Expected);
    }
}
