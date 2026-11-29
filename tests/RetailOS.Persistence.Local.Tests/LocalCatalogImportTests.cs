using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Pricing;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalCatalogImportTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-import-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic import password";
    private const string Header = "sku,nombre,departamento,unidad,codigo,costo,precio\n";
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, string Token, CatalogService Catalog, PriceBookService Prices, CatalogImportService Import, Guid List)> Setup()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var token = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var list = (await prices.CreateListAsync(token, "Menudeo")).Value!.Id;
        return (identity, token, catalog, prices, new CatalogImportService(identity, new LocalCatalogImport(store)), list);
    }

    [TestMethod]
    public async Task ImportsProductsDepartmentsAndFixedPricesTogether()
    {
        var (_, token, catalog, prices, import, list) = await Setup();
        var result = await import.ImportNewAsync(token, list, Header + "0001,Bistec,Carnicería,kg,000123,180,250\n0002,Leche,Abarrotes,pza,000124,15,20", .3m);
        Assert.AreEqual(CatalogStatus.Success, result.Status);
        Assert.AreEqual(2, result.Created);
        var products = (await catalog.SearchAsync(token, "")).Value!;
        Assert.AreEqual(2, products.Count);
        Assert.AreEqual(2, (await catalog.ListDepartmentsAsync(token)).Value!.Count);
        var beef = products.Single(x => x.Product.Sku == "0001");
        var quote = (await prices.QuoteAsync(token, beef.Product.Id, list, 1m)).Value!;
        Assert.AreEqual(250m, quote.UnitPrice);
        Assert.IsTrue(quote.RequiresApproval);
    }

    [TestMethod]
    public async Task ExistingCodeRollsBackEntireBatchAndCashierCannotImport()
    {
        var (identity, token, catalog, _, import, list) = await Setup();
        Assert.AreEqual(CatalogStatus.Success, (await import.ImportNewAsync(token, list, Header + "0001,Uno,Demo,pza,000123,10,20", .3m)).Status);
        var rejected = await import.ImportNewAsync(token, list, Header + "0002,Dos,Nuevo,pza,000124,10,20\n0003,Tres,Nuevo,pza,000123,10,20", .3m);
        Assert.AreEqual(CatalogStatus.Duplicate, rejected.Status);
        Assert.AreEqual(0, rejected.Created);
        Assert.AreEqual(1, (await catalog.SearchAsync(token, "")).Value!.Count);
        Assert.AreEqual(1, (await catalog.ListDepartmentsAsync(token)).Value!.Count);
        await identity.CreateUserAsync(token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(CatalogStatus.Denied, (await import.ImportNewAsync(cashier, list, Header + "X,X,Demo,pza,Y,10,20", .3m)).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.ImportNewAsync(token, list, Header + "X,X,Demo,pza,Y,-10,20", .3m)).Status);
    }
}
