using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Plugins;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Plugins;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalIndustryTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-industry-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic industry passphrase";
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, IndustryService Service, string Token)> Open(string name)
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, name + ".db"));
        await identity.InitializeAsync();
        if (await identity.GetInstallationAsync() is null)
            await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var token = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        return (identity, new IndustryService(identity, new LocalIndustryRepository(store)), token);
    }

    /// <summary>Verifies: Selection Survives Reopen And Is Isolated By Installation.</summary>
    [TestMethod]
    public async Task SelectionSurvivesReopenAndIsIsolatedByInstallation()
    {
        var (_, service, token) = await Open("first");
        Assert.AreEqual(0, (await service.ReadAsync(token)).Value!.ModuleIds.Count);
        Assert.AreEqual(CatalogStatus.Success, (await service.SaveAsync(token, ["dairy", "grocery", "dairy"])).Status);
        var (_, reopened, next) = await Open("first");
        var state = (await reopened.ReadAsync(next)).Value!;
        CollectionAssert.AreEqual(new[] { "dairy", "grocery" }, state.ModuleIds.ToArray());
        Assert.AreEqual(1, state.Products.Count(x => x.Id == "mx.generic.milk-1l"));
        var (_, other, otherToken) = await Open("second");
        Assert.AreEqual(0, (await other.ReadAsync(otherToken)).Value!.ModuleIds.Count);
        Assert.AreEqual(CatalogStatus.Invalid, (await reopened.SaveAsync(next, ["unknown"])).Status);
        Assert.AreEqual(2, (await reopened.ReadAsync(next)).Value!.ModuleIds.Count);
        Assert.AreEqual(CatalogStatus.Success, (await reopened.SaveAsync(next, [])).Status);
        Assert.AreEqual(0, (await reopened.ReadAsync(next)).Value!.Products.Count);
    }

    /// <summary>Verifies: Cashier May Read But Not Change Selection And Invalid Token Is Denied.</summary>
    [TestMethod]
    public async Task CashierMayReadButNotChangeSelectionAndInvalidTokenIsDenied()
    {
        var (identity, service, token) = await Open("first");
        await identity.CreateUserAsync(token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(CatalogStatus.Success, (await service.ReadAsync(cashier)).Status);
        Assert.AreEqual(CatalogStatus.Denied, (await service.SaveAsync(cashier, ["dairy"])).Status);
        Assert.AreEqual(CatalogStatus.Denied, (await service.ReadAsync("invalid")).Status);
    }
}
