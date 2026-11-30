using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Inventory;
using RetailOS.Persistence.Local.Inventory;
using RetailOS.Domain.Inventory;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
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
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, string Token, CatalogService Catalog, PriceBookService Prices, CatalogImportService Import, Guid List)> Setup(bool createList = true)
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var token = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var list = createList ? (await prices.CreateListAsync(token, "Menudeo")).Value!.Id : Guid.Empty;
        return (identity, token, catalog, prices, new CatalogImportService(identity, new LocalCatalogImport(store)), list);
    }

    /// <summary>Verifies: Imports Products Departments And Fixed Prices Together.</summary>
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

    /// <summary>Verifies: Existing Code Rolls Back Entire Batch And Cashier Cannot Import.</summary>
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
    /// <summary>Verifies: Quick Product Creates Default List And Sale Ready Product Atomically.</summary>
    [TestMethod]
    public async Task QuickProductCreatesDefaultListAndSaleReadyProductAtomically()
    {
        var (_, token, catalog, prices, import, _) = await Setup(false);
        var draft = new QuickProductDraft("00123", "Jamón", "Cremería", "kg", 120m, 180m);
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(token, draft)).Status);
        var product = (await catalog.SearchAsync(token, "00123")).Value!.Single();
        var list = (await prices.ListsAsync(token)).Value!.Single();
        Assert.AreEqual("Menudeo", list.Name);
        var quote = (await prices.QuoteAsync(token, product.Product.Id, list.Id, .75m)).Value!;
        Assert.AreEqual(180m, quote.UnitPrice);
        Assert.IsFalse(quote.RequiresApproval);
        Assert.AreEqual(CatalogStatus.Duplicate, (await import.CreateQuickAsync(token, draft with { Department = "Otro" })).Status);
        Assert.AreEqual(1, (await catalog.ListDepartmentsAsync(token)).Value!.Count);
        Assert.AreEqual(1, (await prices.ListsAsync(token)).Value!.Count);
    }

    /// <summary>Verifies: Generic Template Sku Does Not Create Fake Barcode Or Overwrite Existing Price.</summary>
    [TestMethod]
    public async Task GenericTemplateSkuDoesNotCreateFakeBarcodeOrOverwriteExistingPrice()
    {
        var (_, token, catalog, prices, import, _) = await Setup(false);
        var draft = new QuickProductDraft("MX.GENERIC.LEMON", "Limón", "Frutería", "kg", 15m, 25m, false);
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(token, draft)).Status);
        var product = (await catalog.SearchAsync(token, draft.Code)).Value!.Single();
        Assert.AreEqual(0, product.Product.Barcodes.Count);
        Assert.AreEqual(CatalogStatus.Duplicate, (await import.CreateQuickAsync(token, draft with { SalePrice = 30m })).Status);
        var list = (await prices.ListsAsync(token)).Value!.Single();
        Assert.AreEqual(25m, (await prices.QuoteAsync(token, product.Product.Id, list.Id, 1m)).Value!.UnitPrice);
    }

    /// <summary>Verifies: Quick Product Rejects Invalid And Unauthorized Requests Without Creating List.</summary>
    [TestMethod]
    public async Task QuickProductRejectsInvalidAndUnauthorizedRequestsWithoutCreatingList()
    {
        var (identity, token, catalog, prices, import, _) = await Setup(false);
        var draft = new QuickProductDraft("00123", "Jamón", "Cremería", "kg", 120m, 180m);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { SalePrice = 0 })).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { Unit = "unknown" })).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { Cost = -1 })).Status);
        await identity.CreateUserAsync(token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(CatalogStatus.Denied, (await import.CreateQuickAsync(cashier, draft)).Status);
        Assert.AreEqual(0, (await prices.ListsAsync(token)).Value!.Count);
        Assert.AreEqual(0, (await catalog.SearchAsync(token, "")).Value!.Count);
    }
    /// <summary>Verifies: Quick Opening Creates Product Price Balance And Ledger Only Once.</summary>
    [TestMethod]
    public async Task QuickOpeningCreatesProductPriceBalanceAndLedgerOnlyOnce()
    {
        var (identity, token, catalog, prices, import, _) = await Setup(false);
        var draft = new QuickProductDraft("OPEN-1", "Limón", "Frutería", "kg", 15m, 25m, false, 3.75m);
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(token, draft)).Status);
        var product = (await catalog.SearchAsync(token, draft.Code)).Value!.Single();
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        var inventory = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store));
        Assert.AreEqual(3.75m, (await inventory.GetStockAsync(token, product.Product.Id)).Value!.Quantity);
        var ledger = (await inventory.GetLedgerAsync(token, product.Product.Id)).Value!.Single();
        Assert.AreEqual(InventoryMovementKind.Opening, ledger.Kind);
        Assert.AreEqual(15m, ledger.CostPerStockUnit!.Value);
        Assert.AreEqual(CatalogStatus.Duplicate, (await import.CreateQuickAsync(token, draft)).Status);
        Assert.AreEqual(3.75m, (await inventory.GetStockAsync(token, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1, (await inventory.GetLedgerAsync(token, product.Product.Id)).Value!.Count);
        var list = (await prices.ListsAsync(token)).Value!.Single();
        Assert.AreEqual(25m, (await prices.QuoteAsync(token, product.Product.Id, list.Id, 1m)).Value!.UnitPrice);
    }

    /// <summary>Verifies: Invalid Opening Quantity Leaves No Product Or Price List.</summary>
    [TestMethod]
    public async Task InvalidOpeningQuantityLeavesNoProductOrPriceList()
    {
        var (_, token, catalog, prices, import, _) = await Setup(false);
        var draft = new QuickProductDraft("OPEN-2", "Lápiz", "Papelería", "pza", 2m, 5m, false, .5m);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft)).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { OpeningQuantity = -1m })).Status);
        Assert.AreEqual(0, (await catalog.SearchAsync(token, "")).Value!.Count);
        Assert.AreEqual(0, (await prices.ListsAsync(token)).Value!.Count);
    }

    /// <summary>Checks automatic price tiers in one list, including the approval floor and atomic rejection of invalid tiers.</summary>
    [TestMethod]
    public async Task WholesaleTierAppliesAtThresholdWithoutSwitchingPriceList()
    {
        var (identity, token, catalog, prices, import, _) = await Setup(false);
        var draft = new QuickProductDraft("VOL-1", "Leche", "Abarrotes", "pza", 15m, 25m,
            false, 12m, 20m, 6m);
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(token, draft)).Status);
        var product = (await catalog.SearchAsync(token, draft.Code)).Value!.Single();
        var list = (await prices.ListsAsync(token)).Value!.Single();
        Assert.AreEqual(25m, (await prices.QuoteAsync(token, product.Product.Id, list.Id, 5m)).Value!.UnitPrice);
        var bulk = (await prices.QuoteAsync(token, product.Product.Id, list.Id, 6m)).Value!;
        Assert.AreEqual(20m, bulk.UnitPrice);
        Assert.IsTrue(bulk.RequiresApproval);
        var pos = new PosSession(identity, catalog, prices, token);
        Assert.AreEqual(PosStatus.Success, (await pos.OpenAsync(list.Id)).Status);
        Assert.AreEqual(125m, (await pos.AddCodeAsync(draft.Code, 5m)).Cart!.Total);
        Assert.AreEqual(120m, (await pos.AddCodeAsync(draft.Code, 1m)).Cart!.Total);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { Code = "BAD", WholesalePrice = 26m })).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { Code = "BAD", WholesaleMinimumQuantity = null })).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { Code = "BAD", WholesaleMinimumQuantity = 2.5m })).Status);
        Assert.AreEqual(1, (await catalog.SearchAsync(token, "")).Value!.Count);
    }

    /// <summary>Checks stable template identity independently of the mutable commercial SKU.</summary>
    [TestMethod]
    public async Task MasterLinkSurvivesSkuChangeAndRejectsDuplicateTemplate()
    {
        var (_, token, catalog, _, import, _) = await Setup(false);
        var draft = new QuickProductDraft("LIM-001", "Limón", "Frutería", "kg", 15m, 25m,
            false, MasterTemplateId: "mx.generic.lemon");
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(token, draft)).Status);
        var product = (await catalog.SearchAsync(token, "LIM-001")).Value!.Single();
        Assert.AreEqual("mx.generic.lemon", product.MasterTemplateId);
        var p = product.Product;
        var updated = await catalog.SaveAsync(token, new(p.Id, product.Version, "LIM-002", p.Name, p.DepartmentId,
            p.Kind, p.StockUnit, p.PurchaseUnit, p.SaleUnit, p.Barcodes, true));
        Assert.AreEqual(CatalogStatus.Success, updated.Status);
        Assert.AreEqual("mx.generic.lemon", updated.Value!.MasterTemplateId);
        Assert.AreEqual(CatalogStatus.Duplicate, (await import.CreateQuickAsync(token, draft with { Code = "LIM-003" })).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await import.CreateQuickAsync(token, draft with { Code = "BAD", MasterTemplateId = "unknown" })).Status);
        Assert.AreEqual(1, (await catalog.SearchAsync(token, "mx.generic.lemon")).Value!.Count);
    }

    /// <summary>Imports an extended CSV as one transaction including per-row opening quantities and quantity prices.</summary>
    [TestMethod]
    public async Task ExtendedCsvCreatesOpeningStockAndPricesAndRejectsRepeatedBatch()
    {
        var (identity, token, catalog, prices, import, list) = await Setup();
        const string csv = "sku,nombre,departamento,unidad,codigo,costo,precio,plantilla,existencia,mayoreo,cantidad_mayoreo\n" +
            "BULK-LIM,Limón,Frutería,kg,,10,20,mx.generic.lemon,3.5,18,2\n" +
            "BULK-HB,Lápiz,Papelería,pza,,2,5,mx.generic.pencil-hb,12,4,6";
        Assert.AreEqual(CatalogStatus.Success, (await import.ImportNewAsync(token, list, csv, .30m)).Status);
        var products = (await catalog.SearchAsync(token, "")).Value!;
        Assert.AreEqual(2, products.Count);
        var lime = products.Single(x => x.Product.Sku == "BULK-LIM");
        var pencil = products.Single(x => x.Product.Sku == "BULK-HB");
        var inventory = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(new LocalStore(Path.Combine(folder, "store.db"))));
        Assert.AreEqual(3.5m, (await inventory.GetStockAsync(token, lime.Product.Id)).Value!.Quantity);
        Assert.AreEqual(12m, (await inventory.GetStockAsync(token, pencil.Product.Id)).Value!.Quantity);
        Assert.AreEqual(18m, (await prices.QuoteAsync(token, lime.Product.Id, list, 2m)).Value!.UnitPrice);
        Assert.AreEqual("mx.generic.lemon", lime.MasterTemplateId);
        Assert.AreEqual(CatalogStatus.Duplicate, (await import.ImportNewAsync(token, list, csv, .30m)).Status);
        Assert.AreEqual(3.5m, (await inventory.GetStockAsync(token, lime.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1, (await inventory.GetLedgerAsync(token, lime.Product.Id)).Value!.Count);
    }

    /// <summary>Rejects an entire batch when a later row contains a fractional piece quantity.</summary>
    [TestMethod]
    public async Task ExtendedCsvRejectsInvalidOpeningWithoutPartialImport()
    {
        var (_, token, catalog, _, import, list) = await Setup();
        const string csv = "sku,nombre,departamento,unidad,codigo,costo,precio,plantilla,existencia,mayoreo,cantidad_mayoreo\n" +
            "LIM,Limón,Frutería,kg,,10,20,mx.generic.lemon,3.5,,\n" +
            "HB,Lápiz,Papelería,pza,,2,5,mx.generic.pencil-hb,0.5,,";
        Assert.AreEqual(CatalogStatus.Invalid, (await import.ImportNewAsync(token, list, csv, .30m)).Status);
        Assert.AreEqual(0, (await catalog.SearchAsync(token, "")).Value!.Count);
    }
}
