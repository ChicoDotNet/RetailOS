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

    /// <summary>Verifies authorized package installation, branch activation, import and preservation of existing commercial products across a package update.</summary>
    [TestMethod]
    public async Task SignedCatalogIsConsumedWithoutMutatingCommercialProducts()
    {
        var (identity, _, owner) = await Open("first");
        await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        using var signer = System.Security.Cryptography.RSA.Create(2048);
        var packages = new LocalIndustryPackageStore(Path.Combine(folder, "plugins"), signer.ExportSubjectPublicKeyInfoPem(), new Version(1, 0, 0));
        var installer = new IndustryPackageInstallation(identity, packages);
        var bytes = IndustryPackageCodec.Sign(new(1, "butchery", "1.0.0", "1.0.0",
            [new("mx.generic.synthetic-cut", "Corte sintético", "kg"), new("mx.generic.synthetic-cut-two", "Otro corte", "kg")]), signer);
        Assert.AreEqual(IndustryPackageInstallStatus.Denied, await installer.InstallAsync(cashier, bytes));
        Assert.IsNull(packages.Read("butchery"));
        Assert.AreEqual(IndustryPackageInstallStatus.Installed, await installer.InstallAsync(owner, bytes));
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        var repo = new LocalIndustryRepository(store);
        var source = new InstalledIndustryCatalogSource(packages);
        var service = new IndustryService(identity, repo, source);
        var import = new CatalogImportService(identity, new RetailOS.Persistence.Local.Catalog.LocalCatalogImport(store), source, repo);
        var catalog = new CatalogService(identity, new RetailOS.Persistence.Local.Catalog.LocalCatalogRepository(store));
        var draft = new QuickProductDraft("CUT-1", "Mi corte", "Carnicería", "kg", 10, 20, false, 2, MasterTemplateId: "mx.generic.synthetic-cut");
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(owner, draft)).Status);
        var selected = (await service.SaveAsync(owner, ["butchery"])).Value!;
        Assert.AreEqual(2, selected.Products.Count);
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(owner, draft)).Status);
        var prices = new RetailOS.Application.Pricing.PriceBookService(identity, new RetailOS.Persistence.Local.Pricing.LocalPriceBook(store));
        var list = (await prices.ListsAsync(owner)).Value!.Single();
        const string csv = "sku,nombre,departamento,unidad,codigo,costo,precio,plantilla,existencia,mayoreo,cantidad_mayoreo\n" +
            "CUT-2,Otro corte,Carnicería,kg,,11,22,mx.generic.synthetic-cut-two,3,,";
        Assert.IsTrue((await import.PreviewAsync(owner, csv)).IsValid);
        Assert.AreEqual(CatalogStatus.Success, (await import.ImportNewAsync(owner, list.Id, csv, .3m)).Status);
        var update = IndustryPackageCodec.Sign(new(1, "butchery", "1.1.0", "1.0.0", []), signer);
        Assert.AreEqual(IndustryPackageInstallStatus.Installed, await installer.InstallAsync(owner, update));
        Assert.AreEqual(0, (await service.ReadAsync(owner)).Value!.Products.Count);
        Assert.IsFalse((await import.PreviewAsync(owner, csv)).IsValid);
        Assert.AreEqual(2, (await catalog.SearchAsync(owner, "")).Value!.Count);
        var item = (await catalog.SearchAsync(owner, "CUT-1")).Value!.Single();
        Assert.AreEqual("Mi corte", item.Product.Name);
        Assert.AreEqual("mx.generic.synthetic-cut", item.MasterTemplateId);
        Assert.AreEqual(20m, (await prices.QuoteAsync(owner, item.Product.Id, list.Id, 1)).Value!.UnitPrice);
        var inventory = new RetailOS.Application.Inventory.InventoryPurchasingService(identity, new RetailOS.Persistence.Local.Inventory.LocalInventoryPurchasing(store));
        Assert.AreEqual(2m, (await inventory.GetStockAsync(owner, item.Product.Id)).Value!.Quantity);
    }
}
