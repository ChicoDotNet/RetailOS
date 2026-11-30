using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Pricing;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Pricing;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalPriceBookTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-prices-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic owner password";
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private sealed class FixedClock : TimeProvider
    {
        /// <summary>Returns the fixed timestamp for price validity tests.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, CatalogService Catalog, PriceBookService Prices, string Token, ProductEntry Product, Guid List)> Setup()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var token = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var department = (await catalog.CreateDepartmentAsync(token, "Carnicería")).Value!;
        var kg = UnitOfMeasure.Create("kg", QuantityDimension.Mass, 1m);
        var g = UnitOfMeasure.Create("g", QuantityDimension.Mass, .001m);
        var product = (await catalog.SaveAsync(token, new(null, 0, "0001", "Bistec", department.Id, ProductKind.Stocked, kg, kg, g, ["0012345"]))).Value!;
        var prices = new PriceBookService(identity, new LocalPriceBook(store), new FixedClock());
        var list = (await prices.CreateListAsync(token, "Menudeo")).Value!;
        return (identity, catalog, prices, token, product, list.Id);
    }

    private static PriceDraft Draft(ProductEntry p, Guid list) => new(p.Product.Id, p.Version, list, false, 180m, PriceMethod.Fixed, .26m, .01m, .25m, 1m, Now.AddDays(-1));

    /// <summary>Verifies: Price Persists And Versioned Branch Tier Wins.</summary>
    [TestMethod]
    public async Task PricePersistsAndVersionedBranchTierWins()
    {
        var (identity, _, prices, token, p, list) = await Setup();
        var draft = Draft(p, list);
        Assert.AreEqual(PriceBookStatus.Success, (await prices.AddRuleAsync(token, draft)).Status);
        var bulk = draft with { BranchOnly = true, MinimumQuantity = 1000m, Value = .24m };
        Assert.AreEqual(PriceBookStatus.Success, (await prices.AddRuleAsync(token, bulk)).Status);
        var updated = await prices.AddRuleAsync(token, bulk with { Value = .23m });
        Assert.AreEqual(2, updated.Value!.Rule.Version);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        var next = new PriceBookService(identity, new LocalPriceBook(reopened), new FixedClock());
        Assert.AreEqual(.26m, (await next.QuoteAsync(token, p.Product.Id, list, 500m)).Value!.UnitPrice);
        var quote = (await next.QuoteAsync(token, p.Product.Id, list, 1000m)).Value!;
        Assert.AreEqual(.23m, quote.UnitPrice);
        Assert.AreEqual(2, quote.RuleVersion);
        Assert.IsTrue(quote.RequiresApproval);
        Assert.AreEqual(1, (await next.ListsAsync(token)).Value!.Count);
        Assert.AreEqual(PriceBookStatus.Duplicate, (await next.CreateListAsync(token, " menudeo ")).Status);
    }

    /// <summary>Verifies: Cashier Can Quote But Cannot Write And Stale Product Fails Closed.</summary>
    [TestMethod]
    public async Task CashierCanQuoteButCannotWriteAndStaleProductFailsClosed()
    {
        var (identity, catalog, prices, token, p, list) = await Setup();
        var draft = Draft(p, list);
        await prices.AddRuleAsync(token, draft);
        await identity.CreateUserAsync(token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(PriceBookStatus.Success, (await prices.QuoteAsync(cashier, p.Product.Id, list, 1m)).Status);
        Assert.AreEqual(PriceBookStatus.Denied, (await prices.AddRuleAsync(cashier, draft)).Status);
        Assert.AreEqual(PriceBookStatus.Denied, (await prices.CreateListAsync(cashier, "Mayoreo")).Status);
        Assert.AreEqual(PriceBookStatus.Denied, (await prices.QuoteAsync("invalid", p.Product.Id, list, 1m)).Status);
        var product = p.Product;
        var revised = await catalog.SaveAsync(token, new(product.Id, p.Version, product.Sku, "Bistec nuevo", product.DepartmentId,
            product.Kind, product.StockUnit, product.PurchaseUnit, product.SaleUnit, product.Barcodes));
        Assert.AreEqual(CatalogStatus.Success, revised.Status);
        Assert.AreEqual(PriceBookStatus.StaleProduct, (await prices.QuoteAsync(token, product.Id, list, 1m)).Status);
        Assert.AreEqual(PriceBookStatus.StaleProduct, (await prices.AddRuleAsync(token, draft)).Status);
    }

    /// <summary>Verifies: Rejects Invalid Missing And Future Prices.</summary>
    [TestMethod]
    public async Task RejectsInvalidMissingAndFuturePrices()
    {
        var (_, _, prices, token, p, list) = await Setup();
        var draft = Draft(p, list);
        Assert.AreEqual(PriceBookStatus.Invalid, (await prices.AddRuleAsync(token, draft with { Increment = 0m })).Status);
        Assert.AreEqual(PriceBookStatus.NotFound, (await prices.AddRuleAsync(token, draft with { ListId = Guid.NewGuid() })).Status);
        Assert.AreEqual(PriceBookStatus.NotFound, (await prices.QuoteAsync(token, p.Product.Id, list, 1m)).Status);
        Assert.AreEqual(PriceBookStatus.Success, (await prices.AddRuleAsync(token, draft with { ValidFrom = Now.AddDays(1) })).Status);
        Assert.AreEqual(PriceBookStatus.NotFound, (await prices.QuoteAsync(token, p.Product.Id, list, 1m)).Status);
        Assert.AreEqual(PriceBookStatus.Invalid, (await prices.QuoteAsync(token, p.Product.Id, list, 0m)).Status);
    }
}
