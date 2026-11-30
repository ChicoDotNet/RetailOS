using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using RetailOS.Application.Identity;
using RetailOS.Persistence.Local.Identity;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalIdentityStoreTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-identity-" + Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(folder, "identity.db");
    private const string Password = "synthetic owner passphrase";
    private readonly ManualClock clock = new();
    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        /// <summary>Returns the configured test clock time.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    private async Task<LocalIdentityStore> Create(bool provision = true)
    {
        var store = new LocalIdentityStore(DbPath, clock);
        await store.InitializeAsync();
        if (provision) Assert.IsTrue(await store.ProvisionAsync(new("Empresa ficticia", "Sucursal demo", "owner", Password)));
        return store;
    }

    /// <summary>Verifies: Provision Once Persists Scope And Hash Across Restart.</summary>
    [TestMethod]
    public async Task ProvisionOncePersistsScopeAndHashAcrossRestart()
    {
        var store = await Create(false);
        Assert.IsNull(await store.GetInstallationAsync());
        Assert.AreEqual(LoginStatus.NotProvisioned, (await store.LoginAsync("owner", Password)).Status);
        Assert.IsTrue(await store.ProvisionAsync(new("Empresa ficticia", "Sucursal demo", "Owner", Password)));
        var first = await store.GetInstallationAsync();
        Assert.IsNotNull(first);
        Assert.AreNotEqual(Guid.Empty, first.Scope.TenantId);
        Assert.IsFalse(await store.ProvisionAsync(new("Otra", "Otra", "other", Password)));
        var reopened = new LocalIdentityStore(DbPath, clock);
        await reopened.InitializeAsync();
        Assert.AreEqual(first, await reopened.GetInstallationAsync());
        var login = await reopened.LoginAsync(" OWNER ", Password);
        Assert.AreEqual(LoginStatus.Success, login.Status);
        Assert.AreEqual(LocalRole.Owner, login.Session!.Role);
        Assert.AreEqual(first, login.Session.Installation);
        Assert.IsNotNull(await reopened.AuthorizeAsync(login.Session.Token, LocalPermission.ReadCatalog));
        Assert.AreEqual(LoginStatus.Rejected, (await reopened.LoginAsync("owner", "incorrect")).Status);
        await using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT PasswordHash FROM LocalUsers;";
        var hash = (string)(await cmd.ExecuteScalarAsync())!;
        Assert.AreNotEqual(Password, hash);
        Assert.IsFalse(hash.Contains(Password, StringComparison.Ordinal));
    }

    /// <summary>Verifies: Lockout Persists And Expires.</summary>
    [TestMethod]
    public async Task LockoutPersistsAndExpires()
    {
        var store = await Create();
        for (var i = 0; i < 5; i++) Assert.AreNotEqual(LoginStatus.Success, (await store.LoginAsync("owner", "incorrect")).Status);
        var reopened = new LocalIdentityStore(DbPath, clock);
        await reopened.InitializeAsync();
        Assert.AreEqual(LoginStatus.Locked, (await reopened.LoginAsync("owner", Password)).Status);
        clock.Now = clock.Now.AddMinutes(16);
        Assert.AreEqual(LoginStatus.Success, (await reopened.LoginAsync("owner", Password)).Status);
        Assert.AreEqual(LoginStatus.Rejected, (await reopened.LoginAsync("missing", Password)).Status);
    }

    /// <summary>Verifies: Session Expires And Logout Revokes Token.</summary>
    [TestMethod]
    public async Task SessionExpiresAndLogoutRevokesToken()
    {
        var store = await Create();
        var first = (await store.LoginAsync("owner", Password)).Session!;
        Assert.IsNotNull(await store.AuthorizeAsync(first.Token, LocalPermission.ManageIdentity));
        Assert.IsNull(await store.AuthorizeAsync("invented", LocalPermission.ManageIdentity));
        store.Logout(first.Token);
        Assert.IsNull(await store.AuthorizeAsync(first.Token, LocalPermission.ManageIdentity));
        var second = (await store.LoginAsync("owner", Password)).Session!;
        clock.Now = clock.Now.AddHours(9);
        Assert.IsNull(await store.AuthorizeAsync(second.Token, LocalPermission.ManageIdentity));
    }

    /// <summary>Verifies: Owner Creates Cashier And Disabling Revokes Existing Session.</summary>
    [TestMethod]
    public async Task OwnerCreatesCashierAndDisablingRevokesExistingSession()
    {
        var store = await Create();
        var owner = (await store.LoginAsync("owner", Password)).Session!;
        Assert.IsFalse(await store.CreateUserAsync("invented", new("cashier", Password, LocalRole.Cashier)));
        Assert.IsTrue(await store.CreateUserAsync(owner.Token, new("cashier", Password, LocalRole.Cashier)));
        Assert.IsFalse(await store.CreateUserAsync(owner.Token, new(" CASHIER ", Password, LocalRole.Manager)));
        Assert.IsFalse(await store.CreateUserAsync(owner.Token, new("second-owner", Password, LocalRole.Owner)));
        var cashier = (await store.LoginAsync("cashier", Password)).Session!;
        Assert.IsNotNull(await store.AuthorizeAsync(cashier.Token, LocalPermission.Checkout));
        Assert.IsNull(await store.AuthorizeAsync(cashier.Token, LocalPermission.ManageIdentity));
        Assert.IsFalse(await store.DisableUserAsync(cashier.Token, "owner"));
        Assert.IsFalse(await store.DisableUserAsync(owner.Token, "owner"));
        Assert.IsTrue(await store.DisableUserAsync(owner.Token, "cashier"));
        Assert.IsNull(await store.AuthorizeAsync(cashier.Token, LocalPermission.Checkout));
        Assert.AreEqual(LoginStatus.Rejected, (await store.LoginAsync("cashier", Password)).Status);
    }

    /// <summary>Verifies: Invalid Provision Does Not Create Installation.</summary>
    [TestMethod]
    public async Task InvalidProvisionDoesNotCreateInstallation()
    {
        var store = await Create(false);
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => store.ProvisionAsync(new(" ", "Demo", "owner", Password)));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => store.ProvisionAsync(new("Demo", "Demo", "owner", "short")));
        Assert.IsNull(await store.GetInstallationAsync());
    }
}
