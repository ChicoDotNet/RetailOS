using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Inventory;
using RetailOS.Domain.Catalog;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Inventory;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalAdvancedPurchasingTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-advanced-purchasing-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic advanced purchasing passphrase";

    /// <summary>Removes synthetic advanced-purchasing databases.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, CatalogService Catalog, AdvancedPurchasingService Advanced,
        InventoryPurchasingService Basic, string Owner, ProductEntry Product, SupplierInfo A, SupplierInfo B)> Setup()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var department = (await catalog.CreateDepartmentAsync(owner, "Abarrotes")).Value!;
        var piece = UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
        var box = UnitOfMeasure.Create("caja", QuantityDimension.Piece, 12m);
        var product = (await catalog.SaveAsync(owner, new(null, 0, "LECHE-1", "Leche", department.Id,
            ProductKind.Stocked, piece, box, piece, []))).Value!;
        var basic = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store));
        var a = (await basic.CreateSupplierAsync(owner, new("Proveedor A"))).Value!;
        var b = (await basic.CreateSupplierAsync(owner, new("Proveedor B"))).Value!;
        return (identity, catalog, new AdvancedPurchasingService(identity, new LocalAdvancedPurchasing(store)),
            basic, owner, product, a, b);
    }

    /// <summary>Maintains one preferred supplier per product, optimistic versions and complete cost/preference history.</summary>
    [TestMethod]
    public async Task SupplierTermsCompareAndPreferenceChangesAreVersioned()
    {
        var (_, _, service, _, owner, product, a, b) = await Setup();
        var first = await service.SaveTermsAsync(owner,
            new(a.Id, product.Product.Id, product.Version, 0, "A-LECHE", 240m, 1m, 3, true, true));
        Assert.AreEqual(InventoryStatus.Success, first.Status);
        Assert.AreEqual(1, first.Value!.Version);

        var second = await service.SaveTermsAsync(owner,
            new(b.Id, product.Product.Id, product.Version, 0, "B-LECHE", 228m, 2m, 1, true, true));
        Assert.AreEqual(InventoryStatus.Success, second.Status);
        var listed = (await service.ListTermsAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(2, listed.Count);
        Assert.AreEqual(b.Id, listed.Single(x => x.Preferred).SupplierId);
        var demotedA = listed.Single(x => x.SupplierId == a.Id);
        Assert.IsFalse(demotedA.Preferred);
        Assert.AreEqual(2, demotedA.Version);

        Assert.AreEqual(InventoryStatus.VersionConflict, (await service.SaveTermsAsync(owner,
            new(a.Id, product.Product.Id, product.Version, 1, "A-LECHE", 220m, 1m, 2, true, true))).Status);
        var updated = await service.SaveTermsAsync(owner,
            new(a.Id, product.Product.Id, product.Version, demotedA.Version, "A-LECHE", 220m, 1m, 2, true, true));
        Assert.AreEqual(InventoryStatus.Success, updated.Status);
        listed = (await service.ListTermsAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(a.Id, listed.Single(x => x.Preferred).SupplierId);
        Assert.AreEqual(220m, listed.First().UnitCostPerPurchaseUnit);

        var history = (await service.CostHistoryAsync(owner, a.Id, product.Product.Id)).Value!;
        Assert.AreEqual(3, history.Count);
        CollectionAssert.AreEqual(new[] { 240m, 240m, 220m }, history.OrderBy(x => x.TermsVersion).Select(x => x.UnitCostPerPurchaseUnit).ToArray());
        Assert.IsTrue(history.Last().Preferred);
    }

    /// <summary>Rejects unauthorized, stale-product and invalid supplier terms without cross-tenant leakage.</summary>
    [TestMethod]
    public async Task TermsValidatePermissionsProductVersionAndTenant()
    {
        var (identity, catalog, service, _, owner, product, a, _) = await Setup();
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        var valid = new SupplierProductTermsDraft(a.Id, product.Product.Id, product.Version, 0, null, 100m, 1m, 0, false, true);
        Assert.AreEqual(InventoryStatus.Denied, (await service.SaveTermsAsync(cashier, valid)).Status);
        Assert.AreEqual(InventoryStatus.Invalid, (await service.SaveTermsAsync(owner, valid with { MinimumOrderQuantity = 0 })).Status);
        Assert.AreEqual(InventoryStatus.Invalid, (await service.SaveTermsAsync(owner, valid with { LeadTimeDays = 366 })).Status);

        var p = product.Product;
        Assert.AreEqual(CatalogStatus.Success, (await catalog.SaveAsync(owner, new(p.Id, product.Version, p.Sku, "Leche actualizada",
            p.DepartmentId, p.Kind, p.StockUnit, p.PurchaseUnit, p.SaleUnit, p.Barcodes))).Status);
        Assert.AreEqual(InventoryStatus.VersionConflict, (await service.SaveTermsAsync(owner, valid)).Status);

        var otherIdentity = new LocalIdentityStore(Path.Combine(folder, "other-identity.db"));
        await otherIdentity.InitializeAsync();
        await otherIdentity.ProvisionAsync(new("Otra empresa", "Sucursal", "other", Password));
        var other = (await otherIdentity.LoginAsync("other", Password)).Session!.Token;
        var otherService = new AdvancedPurchasingService(otherIdentity,
            new LocalAdvancedPurchasing(new LocalStore(Path.Combine(folder, "store.db"))));
        Assert.AreEqual(0, (await otherService.ListTermsAsync(other, product.Product.Id)).Value!.Count);
    }
}
