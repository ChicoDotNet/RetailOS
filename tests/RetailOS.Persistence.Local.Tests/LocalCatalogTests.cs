using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Domain.Catalog;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalCatalogTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-catalog-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic catalog passphrase";
    private static UnitOfMeasure Piece => UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
    private static UnitOfMeasure Kilo => UnitOfMeasure.Create("kg", QuantityDimension.Mass, 1m);
    private static UnitOfMeasure Gram => UnitOfMeasure.Create("g", QuantityDimension.Mass, .001m);

    /// <summary>Removes temporary test data.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, CatalogService Service, string Token)> Create(string name = "identity")
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, name + ".db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var login = await identity.LoginAsync("owner", Password);
        var store = new LocalStore(Path.Combine(folder, "catalog.db"));
        await store.InitializeAsync();
        return (identity, new CatalogService(identity, new LocalCatalogRepository(store)), login.Session!.Token);
    }

    private static ProductDraft Draft(Guid department, string sku = "0001", string barcode = "0012345")
        => new(null, 0, sku, "Bistec de res", department, ProductKind.Stocked, Kilo, Kilo, Gram, [barcode]);

    /// <summary>Verifies: Creates Persistent Department Product And Finds Leading Zero Barcode.</summary>
    [TestMethod]
    public async Task CreatesPersistentDepartmentProductAndFindsLeadingZeroBarcode()
    {
        var (_, service, token) = await Create();
        var department = await service.CreateDepartmentAsync(token, "Carnicería");
        Assert.AreEqual(CatalogStatus.Success, department.Status);
        var saved = await service.SaveAsync(token, Draft(department.Value!.Id));
        Assert.AreEqual(CatalogStatus.Success, saved.Status);
        Assert.AreEqual(1, saved.Value!.Version);
        var (_, reopened, newToken) = await Create();
        var search = await reopened.SearchAsync(newToken, "0012345");
        Assert.AreEqual(CatalogStatus.Success, search.Status);
        Assert.AreEqual(saved.Value.Product.Id, search.Value!.Single().Product.Id);
        Assert.AreEqual(.750m, search.Value!.Single().Product.SaleToStock(750));
        Assert.AreEqual(1, (await reopened.SearchAsync(newToken, "BISTEC")).Value!.Count);
        Assert.AreEqual(1, (await reopened.ListDepartmentsAsync(newToken)).Value!.Count);
    }

    /// <summary>Verifies: Codes Are Unique Across Sku And Barcode And Department Names Are Unique.</summary>
    [TestMethod]
    public async Task CodesAreUniqueAcrossSkuAndBarcodeAndDepartmentNamesAreUnique()
    {
        var (_, service, token) = await Create();
        var department = (await service.CreateDepartmentAsync(token, "Abarrotes")).Value!;
        Assert.AreEqual(CatalogStatus.Duplicate, (await service.CreateDepartmentAsync(token, " abarrotes ")).Status);
        Assert.AreEqual(CatalogStatus.Success, (await service.SaveAsync(token, Draft(department.Id))).Status);
        Assert.AreEqual(CatalogStatus.Duplicate, (await service.SaveAsync(token, Draft(department.Id, "0001", "different"))).Status);
        Assert.AreEqual(CatalogStatus.Duplicate, (await service.SaveAsync(token, Draft(department.Id, "another", "0012345"))).Status);
        Assert.AreEqual(CatalogStatus.Duplicate, (await service.SaveAsync(token, Draft(department.Id, "0012345", "other"))).Status);
        Assert.AreEqual(CatalogStatus.Duplicate, (await service.SaveAsync(token, Draft(department.Id, "third", "0001"))).Status);
        Assert.AreEqual(1, (await service.SearchAsync(token, "")).Value!.Count);
    }

    /// <summary>Verifies: Scope Is Derived From Session And Cashier Cannot Write.</summary>
    [TestMethod]
    public async Task ScopeIsDerivedFromSessionAndCashierCannotWrite()
    {
        var (identity, service, token) = await Create();
        var department = (await service.CreateDepartmentAsync(token, "Carnicería")).Value!;
        await service.SaveAsync(token, Draft(department.Id));
        await identity.CreateUserAsync(token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(CatalogStatus.Denied, (await service.SaveAsync(cashier, Draft(department.Id, "X", "Y"))).Status);
        Assert.AreEqual(CatalogStatus.Denied, (await service.CreateDepartmentAsync(cashier, "Otro")).Status);
        Assert.AreEqual(1, (await service.SearchAsync(cashier, "")).Value!.Count);
        Assert.AreEqual(CatalogStatus.Denied, (await service.SearchAsync(cashier, "", true)).Status);
        Assert.AreEqual(CatalogStatus.Denied, (await service.SearchAsync("invalid", "")).Status);
        var (_, other, otherToken) = await Create("other");
        Assert.AreEqual(0, (await other.SearchAsync(otherToken, "")).Value!.Count);
        Assert.AreEqual(CatalogStatus.NotFound, (await other.SaveAsync(otherToken, Draft(department.Id))).Status);
        var own = (await other.CreateDepartmentAsync(otherToken, "Carnicería")).Value!;
        Assert.AreEqual(CatalogStatus.Success, (await other.SaveAsync(otherToken, Draft(own.Id))).Status);
    }

    /// <summary>Verifies: Updates Use Optimistic Version And Inactive Products Remain In History.</summary>
    [TestMethod]
    public async Task UpdatesUseOptimisticVersionAndInactiveProductsRemainInHistory()
    {
        var (_, service, token) = await Create();
        var department = (await service.CreateDepartmentAsync(token, "Carnicería")).Value!;
        var draft = Draft(department.Id);
        var first = (await service.SaveAsync(token, draft)).Value!;
        var update = draft with { Id = first.Product.Id, ExpectedVersion = first.Version, Name = "Bistec especial", Active = false };
        var second = await service.SaveAsync(token, update);
        Assert.AreEqual(CatalogStatus.Success, second.Status);
        Assert.AreEqual(2, second.Value!.Version);
        Assert.AreEqual(CatalogStatus.VersionConflict, (await service.SaveAsync(token, update)).Status);
        Assert.AreEqual(0, (await service.SearchAsync(token, "")).Value!.Count);
        Assert.AreEqual("Bistec especial", (await service.SearchAsync(token, "", true)).Value!.Single().Product.Name);
        Assert.AreEqual(CatalogStatus.Duplicate, (await service.SaveAsync(token, Draft(department.Id, "NEW", "0012345"))).Status);
        await using var c = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "catalog.db"), Pooling = false }.ToString());
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM CatalogHistory;";
        Assert.AreEqual(2L, (long)(await cmd.ExecuteScalarAsync())!);
    }

    /// <summary>Verifies: Invalid Draft Does Not Write And Search Is Bounded.</summary>
    [TestMethod]
    public async Task InvalidDraftDoesNotWriteAndSearchIsBounded()
    {
        var (_, service, token) = await Create();
        var department = (await service.CreateDepartmentAsync(token, "Demo")).Value!;
        Assert.AreEqual(CatalogStatus.Invalid, (await service.SaveAsync(token, Draft(department.Id) with { Sku = "" })).Status);
        Assert.AreEqual(CatalogStatus.Invalid, (await service.SearchAsync(token, "", limit: 0)).Status);
        Assert.AreEqual(CatalogStatus.Success, (await service.SaveAsync(token, Draft(department.Id, "A", "B"))).Status);
        Assert.AreEqual(CatalogStatus.Success, (await service.SaveAsync(token, Draft(department.Id, "C", "D"))).Status);
        Assert.AreEqual(1, (await service.SearchAsync(token, "", limit: 1)).Value!.Count);
    }
}
