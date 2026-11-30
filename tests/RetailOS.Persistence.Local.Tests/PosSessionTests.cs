using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Pricing;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Pricing;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class PosSessionTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-pos-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic owner password";
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, CatalogService Catalog, PriceBookService Prices, PosSession Pos, string Owner, string Cashier, Guid List, ProductEntry Piece)> Setup()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var list = (await prices.CreateListAsync(owner, "Menudeo")).Value!.Id;
        var department = (await catalog.CreateDepartmentAsync(owner, "Demo")).Value!.Id;
        var piece = UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
        var kg = UnitOfMeasure.Create("kg", QuantityDimension.Mass, 1m);
        var item = (await catalog.SaveAsync(owner, new(null, 0, "0001", "Leche", department, ProductKind.Stocked, piece, piece, piece, ["0012345"]))).Value!;
        var beef = (await catalog.SaveAsync(owner, new(null, 0, "0002", "Bistec", department, ProductKind.Stocked, kg, kg, kg, ["0012346"]))).Value!;
        var start = DateTimeOffset.UtcNow.AddDays(-1);
        await prices.AddRuleAsync(owner, new(item.Product.Id, item.Version, list, false, 10, PriceMethod.Fixed, 20, .01m, .3m, 0, start));
        await prices.AddRuleAsync(owner, new(item.Product.Id, item.Version, list, false, 10, PriceMethod.Fixed, 15, .01m, .3m, 3, start));
        await prices.AddRuleAsync(owner, new(beef.Product.Id, beef.Version, list, false, 150, PriceMethod.Fixed, 250, .01m, .3m, 0, start));
        await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        var pos = new PosSession(identity, catalog, prices, cashier);
        Assert.AreEqual(PosStatus.Success, (await pos.OpenAsync(list)).Status);
        return (identity, catalog, prices, pos, owner, cashier, list, item);
    }

    /// <summary>Verifies: Scanner Uses Exact Code And Aggregate Quantity For Tier.</summary>
    [TestMethod]
    public async Task ScannerUsesExactCodeAndAggregateQuantityForTier()
    {
        var (_, _, _, pos, _, _, _, _) = await Setup();
        Assert.AreEqual(PosStatus.NotFound, (await pos.AddCodeAsync("001234", 1)).Status);
        Assert.AreEqual(PosStatus.Invalid, (await pos.AddCodeAsync("0001", .5m)).Status);
        Assert.AreEqual(20m, (await pos.AddCodeAsync("0012345", 1)).Cart!.Total);
        var bulk = (await pos.AddCodeAsync("0001", 2)).Cart!;
        Assert.AreEqual(45m, bulk.Total);
        Assert.AreEqual(3m, bulk.Lines.Single().Quote.Quantity);
        var line = bulk.Lines.Single();
        Assert.AreEqual(20m, (await pos.SetQuantityAsync(line.Id, 1)).Cart!.Total);
        Assert.AreEqual(207.50m, (await pos.AddCodeAsync("0002", .75m)).Cart!.Total);
    }

    /// <summary>Verifies: Revocation Clears Cart And No New Price Can Be Supplied By Caller.</summary>
    [TestMethod]
    public async Task RevocationClearsCartAndNoNewPriceCanBeSuppliedByCaller()
    {
        var (identity, _, _, pos, owner, _, _, _) = await Setup();
        var added = await pos.AddCodeAsync("0001", 1);
        Assert.AreEqual(PosStatus.Success, added.Status);
        Assert.IsTrue(await identity.DisableUserAsync(owner, "cashier"));
        var denied = await pos.ReadAsync();
        Assert.AreEqual(PosStatus.Denied, denied.Status);
        Assert.IsNull(denied.Cart);
        Assert.AreEqual(PosStatus.Denied, (await pos.AddCodeAsync("0001", 1)).Status);
    }

    /// <summary>Verifies: Product Version Change Cannot Silently Reinterpret Existing Line.</summary>
    [TestMethod]
    public async Task ProductVersionChangeCannotSilentlyReinterpretExistingLine()
    {
        var (_, catalog, _, pos, owner, _, _, item) = await Setup();
        var first = (await pos.AddCodeAsync("0001", 1)).Cart!;
        var p = item.Product;
        await catalog.SaveAsync(owner, new(p.Id, item.Version, p.Sku, "Leche modificada", p.DepartmentId, p.Kind,
            p.StockUnit, p.PurchaseUnit, p.SaleUnit, p.Barcodes));
        var stale = await pos.AddCodeAsync("0001", 1);
        Assert.AreEqual(PosStatus.StaleProduct, stale.Status);
        Assert.AreEqual(first.Total, stale.Cart!.Total);
        Assert.AreEqual(PosStatus.Success, (await pos.RemoveAsync(first.Lines.Single().Id)).Status);
        Assert.AreEqual(PosStatus.StaleProduct, (await pos.AddCodeAsync("0001", 1)).Status);
    }

    /// <summary>Verifies: Hold Resume And Discount Are Demonstration Only.</summary>
    [TestMethod]
    public async Task HoldResumeAndDiscountAreDemonstrationOnly()
    {
        var (_, _, _, pos, _, _, list, _) = await Setup();
        var cart = (await pos.AddCodeAsync("0001", 1)).Cart!;
        var discounted = (await pos.DiscountAsync(cart.Lines.Single().Id, 2m)).Cart!;
        Assert.AreEqual(18m, discounted.Total);
        Assert.IsTrue(discounted.RequiresApproval);
        Assert.AreEqual(PosStatus.BusyCart, (await pos.OpenAsync(Guid.NewGuid())).Status);
        var held = (await pos.HoldAsync()).Cart!;
        Assert.AreEqual(0m, held.Total);
        Assert.AreEqual(cart.Id, held.Held.Single());
        Assert.AreEqual(PosStatus.BusyCart, (await pos.OpenAsync(Guid.NewGuid())).Status);
        Assert.AreEqual(18m, (await pos.ResumeAsync(cart.Id)).Cart!.Total);
        Assert.AreEqual(list, (await pos.ReadAsync()).Cart!.ListId);
    }
}
