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
public sealed class LocalAccountsPayableTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-payables-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic accounts payable passphrase";

    /// <summary>Removes synthetic accounts-payable databases.</summary>
    [TestCleanup]
    public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, AccountsPayableService Payables, InventoryPurchasingService Purchasing,
        string Owner, SupplierInfo Supplier, ProductEntry Product)> Setup()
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
        var product = (await catalog.SaveAsync(owner, new(null, 0, "P-1", "Producto", department.Id,
            ProductKind.Stocked, piece, piece, piece, []))).Value!;
        var purchasing = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store));
        var supplier = (await purchasing.CreateSupplierAsync(owner, new("Proveedor Uno"))).Value!;
        return (identity, new AccountsPayableService(identity, new LocalAccountsPayable(store)), purchasing, owner, supplier, product);
    }

    /// <summary>Creates a payable linked to a received purchase order and reconciles order, receipt and invoice amounts.</summary>
    [TestMethod]
    public async Task InvoiceTracksDueDatePaymentsAndPurchaseReconciliation()
    {
        var (_, payables, purchasing, owner, supplier, product) = await Setup();
        var order = (await purchasing.CreateOrderAsync(owner,
            new(supplier.Id, [new(product.Product.Id, product.Version, 10m, 20m)]))).Value!;
        var line = order.Lines.Single();
        Assert.AreEqual(InventoryStatus.Success, (await purchasing.ReceiveAsync(owner,
            new(Guid.NewGuid(), order.Id, [new(line.Id, 6m)], new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)))).Status);

        var invoiceId = Guid.NewGuid();
        var issued = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var created = await payables.CreateInvoiceAsync(owner,
            new(invoiceId, supplier.Id, "F-001", issued, issued.AddDays(15), 120m, order.Id));
        Assert.AreEqual(InventoryStatus.Success, created.Status);
        Assert.AreEqual(PayableStatus.Open, created.Value!.Status);
        Assert.AreEqual(120m, created.Value.Balance);

        var reconciliation = (await payables.ReconcileAsync(owner, invoiceId)).Value!;
        Assert.AreEqual(200m, reconciliation.OrderNet);
        Assert.AreEqual(120m, reconciliation.ReceivedNet);
        Assert.AreEqual(120m, reconciliation.InvoiceTotal);
        Assert.AreEqual(0m, reconciliation.InvoiceVsReceivedVariance);
        Assert.AreEqual(80m, reconciliation.UnreceivedOrderNet);

        var paymentId = Guid.NewGuid();
        var payment = new SupplierPaymentCommand(paymentId, invoiceId, 50m, issued.AddDays(5), "transfer", "SYN-REF");
        Assert.AreEqual(InventoryStatus.Success, (await payables.PayAsync(owner, payment)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await payables.PayAsync(owner, payment)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await payables.PayAsync(owner, payment with { Amount = 51m })).Status);
        var partial = (await payables.ListOpenAsync(owner)).Value!.Single();
        Assert.AreEqual(PayableStatus.PartiallyPaid, partial.Status);
        Assert.AreEqual(70m, partial.Balance);

        Assert.AreEqual(InventoryStatus.Success, (await payables.PayAsync(owner,
            new(Guid.NewGuid(), invoiceId, 70m, issued.AddDays(10), "cash", null))).Status);
        Assert.AreEqual(0, (await payables.ListOpenAsync(owner)).Value!.Count);
        var history = (await payables.PaymentHistoryAsync(owner, invoiceId)).Value!;
        Assert.AreEqual(2, history.Count);
        Assert.AreEqual(120m, history.Sum(x => x.Amount));
    }

    /// <summary>Rejects duplicate invoice references, overpayments, supplier/order mismatch and unauthorized cashiers.</summary>
    [TestMethod]
    public async Task PayablesFailClosedOnInvalidFinancialWrites()
    {
        var (identity, payables, purchasing, owner, supplier, product) = await Setup();
        var order = (await purchasing.CreateOrderAsync(owner,
            new(supplier.Id, [new(product.Product.Id, product.Version, 1m, 100m)]))).Value!;
        var now = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var invoice = new SupplierInvoiceDraft(Guid.NewGuid(), supplier.Id, "INV-1", now, now.AddDays(30), 100m, order.Id);
        Assert.AreEqual(InventoryStatus.Success, (await payables.CreateInvoiceAsync(owner, invoice)).Status);
        Assert.AreEqual(InventoryStatus.Duplicate, (await payables.CreateInvoiceAsync(owner, invoice with { InvoiceId = Guid.NewGuid() })).Status);
        Assert.AreEqual(InventoryStatus.Invalid, (await payables.PayAsync(owner,
            new(Guid.NewGuid(), invoice.InvoiceId, 101m, now, "transfer", null))).Status);

        var other = (await purchasing.CreateSupplierAsync(owner, new("Proveedor Dos"))).Value!;
        Assert.AreEqual(InventoryStatus.Conflict, (await payables.CreateInvoiceAsync(owner,
            invoice with { InvoiceId = Guid.NewGuid(), SupplierId = other.Id, Reference = "INV-2" })).Status);

        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(InventoryStatus.Denied, (await payables.CreateInvoiceAsync(cashier,
            invoice with { InvoiceId = Guid.NewGuid(), Reference = "INV-3", PurchaseOrderId = null })).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await payables.ListOpenAsync(cashier)).Status);
    }
}
