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
public sealed class LocalSupplierReturnTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-supplier-return-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic supplier return passphrase";

    /// <summary>Removes synthetic supplier-return data.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    /// <summary>Returns received stock to its supplier exactly once and prevents negative inventory.</summary>
    [TestMethod]
    public async Task ReturnToSupplierIsIdempotentAndTraceable()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var department = (await catalog.CreateDepartmentAsync(owner, "Abarrotes")).Value!;
        var unit = UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
        var product = (await catalog.SaveAsync(owner, new(null, 0, "RET-1", "Producto", department.Id,
            ProductKind.Stocked, unit, unit, unit, []))).Value!;
        var purchasing = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store));
        var supplier = (await purchasing.CreateSupplierAsync(owner, new("Proveedor"))).Value!;
        var order = (await purchasing.CreateOrderAsync(owner,
            new(supplier.Id, [new(product.Product.Id, product.Version, 5m, 20m)]))).Value!;
        var receiptId = Guid.NewGuid();
        Assert.AreEqual(InventoryStatus.Success, (await purchasing.ReceiveAsync(owner,
            new(receiptId, order.Id, [new(order.Lines.Single().Id, 5m)], DateTimeOffset.UtcNow))).Status);

        var returns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        var returnId = Guid.NewGuid();
        var command = new SupplierReturnCommand(returnId, supplier.Id, product.Product.Id, product.Version,
            2m, receiptId, "Producto dañado", DateTimeOffset.UtcNow);
        var result = await returns.ReturnAsync(owner, command);
        Assert.AreEqual(InventoryStatus.Success, result.Status);
        Assert.AreEqual(-2m, result.Value!.QuantityDelta);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await returns.ReturnAsync(owner, command)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await returns.ReturnAsync(owner, command with { Quantity = 1m })).Status);
        Assert.AreEqual(3m, (await purchasing.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(InventoryStatus.InsufficientStock, (await returns.ReturnAsync(owner,
            command with { ReturnId = Guid.NewGuid(), Quantity = 4m })).Status);
        Assert.AreEqual(1, (await returns.ListAsync(owner, product.Product.Id)).Value!.Count);
    }
}
