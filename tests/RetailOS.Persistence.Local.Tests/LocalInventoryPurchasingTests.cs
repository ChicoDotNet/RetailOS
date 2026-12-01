using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Inventory;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Purchasing;
using RetailOS.Persistence.Local;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Inventory;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalInventoryPurchasingTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-inventory-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic inventory owner passphrase";
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, CatalogService Catalog, InventoryPurchasingService Service,
        LocalStore Store, string Owner, BranchScope Scope, ProductEntry Product)> Setup()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var owner = (await identity.LoginAsync("owner", Password)).Session!;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var department = (await catalog.CreateDepartmentAsync(owner.Token, "Abarrotes")).Value!;
        var piece = UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
        var box = UnitOfMeasure.Create("caja", QuantityDimension.Piece, 12m);
        var product = (await catalog.SaveAsync(owner.Token, new(null, 0, "0001", "Leche", department.Id,
            ProductKind.Stocked, piece, box, piece, ["0012345"]))).Value!;
        return (identity, catalog, new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store)),
            store, owner.Token, owner.Installation.Scope, product);
    }

    private static SupplierDraft Supplier(string name = "Lácteos del Centro") => new(name, "LCE010101AB1", "4491234567", "compras@example.test");
    private static PurchaseOrderDraft Order(ProductEntry p, Guid supplier, decimal qty = 2m, decimal cost = 240m) =>
        new(supplier, [new(p.Product.Id, p.Version, qty, cost)]);

    /// <summary>Verifies: Supplier Order Partial Receipts And Outbox Are Atomic And Idempotent.</summary>
    [TestMethod]
    public async Task SupplierOrderPartialReceiptsAndOutboxAreAtomicAndIdempotent()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = await service.CreateSupplierAsync(owner, Supplier());
        Assert.AreEqual(InventoryStatus.Success, supplier.Status);
        Assert.AreEqual(InventoryStatus.Duplicate, (await service.CreateSupplierAsync(owner, Supplier("LÁCTEOS DEL CENTRO"))).Status);
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Value!.Id))).Value!;
        Assert.AreEqual(PurchaseOrderStatus.Open, order.Status);
        Assert.AreEqual(12m, order.Lines.Single().PurchaseFactorToStock);
        var line = order.Lines.Single();
        var firstReceipt = new ReceiptCommand(Guid.NewGuid(), order.Id, [new(line.Id, 1m)], DateTimeOffset.UtcNow);
        var first = await service.ReceiveAsync(owner, firstReceipt);
        Assert.AreEqual(InventoryStatus.Success, first.Status);
        Assert.AreEqual(PurchaseOrderStatus.PartiallyReceived, first.Value!.Status);
        Assert.AreEqual(1m, first.Value.Lines.Single().ReceivedQuantity);
        var stock = (await service.GetStockAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(12m, stock.Quantity);
        Assert.AreEqual("pza", stock.Unit);
        var ledger = (await service.GetLedgerAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(1, ledger.Count);
        Assert.AreEqual(12m, ledger[0].QuantityDelta);
        Assert.AreEqual(20m, ledger[0].CostPerStockUnit);
        Assert.AreEqual(firstReceipt.ReceiptId, ledger[0].ReferenceId);
        var pending = await store.GetPendingAsync(scope);
        Assert.AreEqual(1, pending.Count);
        Assert.AreEqual("inventory.stock.changed.v1", pending[0].Kind);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.ReceiveAsync(owner, firstReceipt)).Status);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        var changedReplay = firstReceipt with { Lines = [new(line.Id, 2m)] };
        Assert.AreEqual(InventoryStatus.Conflict, (await service.ReceiveAsync(owner, changedReplay)).Status);
        Assert.AreEqual(InventoryStatus.Conflict,
            (await service.ReceiveAsync(owner, new(Guid.NewGuid(), order.Id, [new(line.Id, 2m)], DateTimeOffset.UtcNow))).Status);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);

        var second = await service.ReceiveAsync(owner,
            new(Guid.NewGuid(), order.Id, [new(line.Id, 1m)], DateTimeOffset.UtcNow));
        Assert.AreEqual(InventoryStatus.Success, second.Status);
        Assert.AreEqual(PurchaseOrderStatus.Received, second.Value!.Status);
        Assert.AreEqual(24m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(2, (await service.GetLedgerAsync(owner, product.Product.Id)).Value!.Count);
        Assert.AreEqual(2, (await store.GetPendingAsync(scope)).Count);
        Assert.AreEqual(InventoryStatus.Conflict,
            (await service.ReceiveAsync(owner, new(Guid.NewGuid(), order.Id, [new(line.Id, 1m)], DateTimeOffset.UtcNow))).Status);
    }

    /// <summary>Verifies: Opening Adjustment Out And Duplicate Commands Never Allow Negative Stock.</summary>
    [TestMethod]
    public async Task OpeningAdjustmentOutAndDuplicateCommandsNeverAllowNegativeStock()
    {
        var (_, _, service, _, owner, _, product) = await Setup();
        var opening = new StockAdjustmentDraft(Guid.NewGuid(), product.Product.Id, product.Version,
            InventoryMovementKind.Opening, 5m, 10m, "Conteo inicial", default);
        Assert.AreEqual(InventoryStatus.Success, (await service.AdjustAsync(owner, opening)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.AdjustAsync(owner, opening)).Status);
        Assert.AreEqual(5m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(InventoryStatus.Conflict,
            (await service.AdjustAsync(owner, opening with { Quantity = 4m })).Status);
        var tooMuch = new StockAdjustmentDraft(Guid.NewGuid(), product.Product.Id, product.Version,
            InventoryMovementKind.AdjustmentOut, 6m, null, "Merma", default);
        Assert.AreEqual(InventoryStatus.InsufficientStock, (await service.AdjustAsync(owner, tooMuch)).Status);
        var loss = tooMuch with { Quantity = 2m };
        Assert.AreEqual(InventoryStatus.Success, (await service.AdjustAsync(owner, loss)).Status);
        Assert.AreEqual(3m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(InventoryStatus.Duplicate,
            (await service.AdjustAsync(owner, opening with { MovementId = Guid.NewGuid() })).Status);
    }

    /// <summary>Verifies: Manager Can Receive And Adjust But Cashier Cannot Manage Inventory.</summary>
    [TestMethod]
    public async Task ManagerCanReceiveAndAdjustButCashierCannotManageInventory()
    {
        var (identity, _, service, _, owner, _, product) = await Setup();
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("manager", Password, LocalRole.Manager)));
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var manager = (await identity.LoginAsync("manager", Password)).Session!.Token;
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(InventoryStatus.Success, (await service.CreateSupplierAsync(manager, Supplier())).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await service.CreateSupplierAsync(cashier, Supplier("Otro"))).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await service.ListSuppliersAsync(cashier)).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await service.GetStockAsync(cashier, product.Product.Id)).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await service.AdjustAsync(cashier,
            new(Guid.NewGuid(), product.Product.Id, product.Version, InventoryMovementKind.Opening, 1, 1, "Inicial", default))).Status);
        Assert.AreEqual(InventoryStatus.Success, (await service.AdjustAsync(manager,
            new(Guid.NewGuid(), product.Product.Id, product.Version, InventoryMovementKind.Opening, 1, 1, "Inicial", default))).Status);
    }

    /// <summary>Verifies: Tenant Isolation And Product Version Are Checked At Write Time.</summary>
    [TestMethod]
    public async Task TenantIsolationAndProductVersionAreCheckedAtWriteTime()
    {
        var (identity, catalog, service, store, owner, scope, product) = await Setup();
        var opening = new StockAdjustmentDraft(Guid.NewGuid(), product.Product.Id, product.Version,
            InventoryMovementKind.Opening, 3m, 10m, "Inicial", default);
        Assert.AreEqual(InventoryStatus.Success, (await service.AdjustAsync(owner, opening)).Status);
        var otherIdentity = new LocalIdentityStore(Path.Combine(folder, "other.db"));
        await otherIdentity.InitializeAsync();
        await otherIdentity.ProvisionAsync(new("Otra", "Otra", "other", Password));
        var other = (await otherIdentity.LoginAsync("other", Password)).Session!;
        var otherService = new InventoryPurchasingService(otherIdentity, new LocalInventoryPurchasing(store));
        Assert.AreEqual(InventoryStatus.NotFound, (await otherService.GetStockAsync(other.Token, product.Product.Id)).Status);
        var p = product.Product;
        var changed = await catalog.SaveAsync(owner, new(p.Id, product.Version, p.Sku, "Leche nueva", p.DepartmentId,
            p.Kind, p.StockUnit, p.PurchaseUnit, p.SaleUnit, p.Barcodes));
        Assert.AreEqual(CatalogStatus.Success, changed.Status);
        Assert.AreEqual(InventoryStatus.VersionConflict, (await service.AdjustAsync(owner,
            opening with { MovementId = Guid.NewGuid() })).Status);
        Assert.AreEqual(3m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(scope.BranchId, (await identity.GetInstallationAsync())!.Scope.BranchId);
    }

    /// <summary>Replays the same purchase order ID, rejects changed content and prevents cancellation after receipt.</summary>
    [TestMethod]
    public async Task PurchaseOrderCreationAndCancellationAreIdempotent()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var id = Guid.NewGuid();
        var draft = Order(product, supplier.Id) with { OrderId = id };
        var created = await service.CreateOrderAsync(owner, draft);
        Assert.AreEqual(InventoryStatus.Success, created.Status);
        Assert.AreEqual(id, created.Value!.Id);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.CreateOrderAsync(owner, draft)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await service.CreateOrderAsync(owner, draft with
        { Lines = [new(product.Product.Id, product.Version, 3, 240)] })).Status);
        Assert.AreEqual(InventoryStatus.Invalid, (await service.CancelOrderAsync(owner, id, "")).Status);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await service.CancelOrderAsync(cashier.Token, id, "Duplicada")).Status);
        Assert.AreEqual(InventoryStatus.Success, (await service.CancelOrderAsync(owner, id, "Duplicada")).Status);
        var cancelled = (await service.ListOrdersAsync(owner)).Value!.Single();
        Assert.AreEqual(PurchaseOrderStatus.Cancelled, cancelled.Status);
        Assert.AreEqual("Duplicada", cancelled.CancellationReason);
        Assert.IsNotNull(cancelled.CancelledBy);
        Assert.IsNotNull(cancelled.CancelledAtUtc);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.CancelOrderAsync(owner, id, "Duplicada")).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await service.CancelOrderAsync(owner, id, "Otra razón")).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await service.ReceiveAsync(owner,
            new(Guid.NewGuid(), id, [new(cancelled.Lines[0].Id, 1)], default))).Status);
        var another = (await service.CreateOrderAsync(owner, Order(product, supplier.Id))).Value!;
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(Guid.NewGuid(), another.Id, [new(another.Lines[0].Id, 1)], default))).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await service.CancelOrderAsync(owner, another.Id, "No procede")).Status);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        var persisted = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(reopened));
        Assert.AreEqual("Duplicada", (await persisted.ListOrdersAsync(owner)).Value!.Single(x => x.Id == id).CancellationReason);
    }

    /// <summary>Reports received amounts from frozen purchase units and prices without creating liabilities or duplicate inventory.</summary>
    [TestMethod]
    public async Task ReceiptHistoryReportsFrozenNetCostsAndScope()
    {
        var (identity, catalog, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id, 3m, 241m))).Value!;
        var line = order.Lines.Single();
        var receiptId = Guid.NewGuid();
        var command = new ReceiptCommand(receiptId, order.Id, [new(line.Id, 1.5m)], default);
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner, command)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.ReceiveAsync(owner, command)).Status);
        var rows = (await service.ListReceiptsAsync(owner, order.Id)).Value!;
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual(receiptId, rows[0].Id);
        Assert.AreEqual(361.50m, rows[0].NetTotal);
        Assert.AreEqual(18m, rows[0].Lines.Single().StockQuantity);
        Assert.AreEqual(241m, rows[0].Lines.Single().UnitCostPerPurchaseUnit);
        Assert.AreEqual(InventoryStatus.NotFound, (await service.ListReceiptsAsync(owner, Guid.NewGuid())).Status);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await service.ListReceiptsAsync(cashier.Token, order.Id)).Status);
        Assert.AreEqual(18m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
    }

    /// <summary>Reconciles a supplier invoice against one receipt, tracks partial payments and rejects duplicated or excessive amounts.</summary>
    [TestMethod]
    public async Task PayableRequiresActualReceiptAndPaymentsNeverChangeInventory()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id))).Value!;
        var receiptId = Guid.NewGuid();
        var payable = new SupplierPayableDraft(Guid.NewGuid(), receiptId, "INV-001", new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 30), 240m);
        var accounting = new SupplierPayableService(identity, new LocalSupplierPayables(store));
        Assert.AreEqual(InventoryStatus.NotFound, (await accounting.RecordAsync(owner, payable)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(receiptId, order.Id, [new(order.Lines[0].Id, 1)], default))).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner, payable with { NetAmount = 239m })).Status);
        var created = await accounting.RecordAsync(owner, payable);
        Assert.AreEqual(InventoryStatus.Success, created.Status);
        Assert.AreEqual(240m, created.Value!.Balance);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await accounting.RecordAsync(owner, payable)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner, payable with { Id = Guid.NewGuid(), Reference = "INV-002" })).Status);
        var pay = new SupplierPaymentDraft(Guid.NewGuid(), payable.Id, 100m, new DateOnly(2026, 12, 1), "Transferencia", "REF-01");
        var partial = await accounting.PayAsync(owner, pay);
        Assert.AreEqual(InventoryStatus.Success, partial.Status);
        Assert.AreEqual(140m, partial.Value!.Balance);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await accounting.PayAsync(owner, pay)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.PayAsync(owner, pay with { Amount = 101m })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.PayAsync(owner, pay with { Id = Guid.NewGuid(), Reference = "ref-01" })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.PayAsync(owner, pay with { Id = Guid.NewGuid(), Amount = 141m })).Status);
        Assert.AreEqual(InventoryStatus.Success, (await accounting.PayAsync(owner, pay with { Id = Guid.NewGuid(), Amount = 140m, Reference = "REF-02" })).Status);
        Assert.AreEqual(0m, (await accounting.ListAsync(owner)).Value!.Single().Balance);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1, (await store.GetPendingAsync(scope)).Count);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        Assert.AreEqual(2, (await new SupplierPayableService(identity, new LocalSupplierPayables(reopened)).ListAsync(owner)).Value!.Single().Payments.Count);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await accounting.ListAsync(cashier.Token)).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await accounting.PayAsync(cashier.Token, pay)).Status);
    }

    /// <summary>Receives multiple products atomically, rejecting an excessive line without writing the other line.</summary>
    [TestMethod]
    public async Task MultiLineReceiptIsAtomicAndKeepsFrozenUnits()
    {
        var (_, catalog, service, store, owner, scope, first) = await Setup();
        var p = first.Product;
        var second = (await catalog.SaveAsync(owner, new(null, 0, "0002", "Yogur", p.DepartmentId,
            ProductKind.Stocked, p.StockUnit, p.PurchaseUnit, p.SaleUnit, []))).Value!;
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var draft = new PurchaseOrderDraft(supplier.Id,
            [new(first.Product.Id, first.Version, 2m, 240m), new(second.Product.Id, second.Version, 1m, 120m)], Guid.NewGuid());
        var order = (await service.CreateOrderAsync(owner, draft)).Value!;
        Assert.AreEqual(2, order.Lines.Count);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.CreateOrderAsync(owner, draft with
        { Lines = draft.Lines.Reverse().ToArray() })).Status);
        var a = order.Lines.Single(x => x.ProductId == first.Product.Id);
        var b = order.Lines.Single(x => x.ProductId == second.Product.Id);
        var bad = new ReceiptCommand(Guid.NewGuid(), order.Id, [new(a.Id, 1m), new(b.Id, 2m)], default);
        Assert.AreEqual(InventoryStatus.Conflict, (await service.ReceiveAsync(owner, bad)).Status);
        Assert.AreEqual(0m, (await service.GetStockAsync(owner, first.Product.Id)).Value!.Quantity);
        Assert.AreEqual(0m, (await service.GetStockAsync(owner, second.Product.Id)).Value!.Quantity);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
        var good = new ReceiptCommand(Guid.NewGuid(), order.Id, [new(a.Id, 2m), new(b.Id, 1m)], default);
        Assert.AreEqual(PurchaseOrderStatus.Received, (await service.ReceiveAsync(owner, good)).Value!.Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await service.ReceiveAsync(owner, good)).Status);
        Assert.AreEqual(24m, (await service.GetStockAsync(owner, first.Product.Id)).Value!.Quantity);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, second.Product.Id)).Value!.Quantity);
        Assert.AreEqual(600m, (await service.ListReceiptsAsync(owner, order.Id)).Value!.Single().NetTotal);
        Assert.AreEqual(2, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Upgrades a pre-I14 database without discarding existing purchase orders, receipts or stock.</summary>
    [TestMethod]
    public async Task PurchaseLifecycleUpgradePreservesExistingReceipts()
    {
        var (_, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id))).Value!;
        var receiptId = Guid.NewGuid();
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(receiptId, order.Id, [new(order.Lines.Single().Id, 1m)], default))).Status);

        var path = Path.Combine(folder, "store.db");
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<LocalDbContext>()
            .UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                { DataSource = path, Pooling = false, ForeignKeys = true }.ToString()).Options;
        await using (var previous = new LocalDbContext(options))
            await previous.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().MigrateAsync("20261130060000_AddMasterAssociation");
        await store.InitializeAsync();
        var recovered = (await service.ListOrdersAsync(owner)).Value!.Single();
        Assert.AreEqual(order.Id, recovered.Id);
        Assert.AreEqual(PurchaseOrderStatus.PartiallyReceived, recovered.Status);
        Assert.AreEqual(1m, recovered.Lines.Single().ReceivedQuantity);
        Assert.AreEqual(receiptId, (await service.ListReceiptsAsync(owner, order.Id)).Value!.Single().Id);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1, (await store.GetPendingAsync(scope)).Count);
        Assert.IsNull(recovered.CancelledBy);
        Assert.AreEqual(InventoryStatus.Conflict, (await service.CancelOrderAsync(owner, order.Id, "No procede")).Status);
    }

    /// <summary>Cost history uses actual receipts from multiple suppliers, ignores open orders and enforces branch authorization.</summary>
    [TestMethod]
    public async Task PurchaseCostHistoryShowsReceivedCostsFromDifferentSuppliers()
    {
        var (identity, _, service, store, owner, _, product) = await Setup();
        var a = (await service.CreateSupplierAsync(owner, Supplier("Proveedor A"))).Value!;
        var b = (await service.CreateSupplierAsync(owner, Supplier("Proveedor B"))).Value!;
        var one = (await service.CreateOrderAsync(owner, Order(product, a.Id, 2m, 240m))).Value!;
        var two = (await service.CreateOrderAsync(owner, Order(product, b.Id, 1m, 216m))).Value!;
        _ = await service.CreateOrderAsync(owner, Order(product, b.Id, 1m, 120m));
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(Guid.NewGuid(), one.Id, [new(one.Lines[0].Id, 1m)], default))).Status);
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(Guid.NewGuid(), two.Id, [new(two.Lines[0].Id, 1m)], default))).Status);
        var costs = (await service.ListPurchaseCostsAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(2, costs.Count);
        Assert.AreEqual(20m, costs.Single(x => x.SupplierId == a.Id).UnitCostPerStockUnit);
        Assert.AreEqual(18m, costs.Single(x => x.SupplierId == b.Id).UnitCostPerStockUnit);
        Assert.AreEqual(1, (await service.ListPurchaseCostsAsync(owner, product.Product.Id, 1)).Value!.Count);
        Assert.AreEqual(InventoryStatus.Invalid, (await service.ListPurchaseCostsAsync(owner, product.Product.Id, 0)).Status);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await service.ListPurchaseCostsAsync(cashier.Token, product.Product.Id)).Status);
        Assert.AreEqual(24m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
    }

    /// <summary>Compares valid supplier offers in frozen purchase units without creating stock, debt or orders.</summary>
    [TestMethod]
    public async Task SupplierOffersCompareOnlyCompatibleValidQuantityAndDate()
    {
        var (identity, catalog, service, store, owner, scope, product) = await Setup();
        var a = (await service.CreateSupplierAsync(owner, Supplier("A"))).Value!;
        var b = (await service.CreateSupplierAsync(owner, Supplier("B"))).Value!;
        var sourcing = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        var today = new DateOnly(2026, 11, 30);
        var first = new SupplierOfferDraft(Guid.NewGuid(), product.Product.Id, product.Version, a.Id, "A-001", 240m, 1m, today, today.AddDays(7), 2);
        Assert.AreEqual(InventoryStatus.Success, (await sourcing.RecordAsync(owner, first)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await sourcing.RecordAsync(owner, first)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await sourcing.RecordAsync(owner, first with { UnitCost = 241m })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await sourcing.RecordAsync(owner, first with { Id = Guid.NewGuid() })).Status);
        var second = first with { Id = Guid.NewGuid(), SupplierId = b.Id, Reference = "B-001", UnitCost = 216m, MinimumQuantity = 2m, LeadDays = 4 };
        Assert.AreEqual(InventoryStatus.Success, (await sourcing.RecordAsync(owner, second)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await sourcing.RecordAsync(owner, second with
        { Id = Guid.NewGuid(), Reference = "EXPIRED", ValidFrom = today.AddDays(-5), ValidUntil = today.AddDays(-1), UnitCost = 100m })).Status);
        var one = (await sourcing.CompareAsync(owner, product.Product.Id, 1m, today)).Value!;
        Assert.AreEqual(a.Id, one.Single().SupplierId);
        var two = (await sourcing.CompareAsync(owner, product.Product.Id, 2m, today)).Value!;
        Assert.AreEqual(2, two.Count);
        Assert.AreEqual(b.Id, two[0].SupplierId);
        Assert.AreEqual(18m, two[0].CostPerStockUnit);
        Assert.AreEqual(0, (await sourcing.CompareAsync(owner, product.Product.Id, 2m, today.AddDays(8))).Value!.Count);
        Assert.AreEqual(0, (await service.ListOrdersAsync(owner)).Value!.Count);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await sourcing.CompareAsync(cashier.Token, product.Product.Id, 2m, today)).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await sourcing.RecordAsync(cashier.Token, first)).Status);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        Assert.AreEqual(2, (await new SupplierSourcingService(identity, new LocalSupplierSourcing(reopened))
            .CompareAsync(owner, product.Product.Id, 2m, today)).Value!.Count);
        var p = product.Product;
        Assert.AreEqual(CatalogStatus.Success, (await catalog.SaveAsync(owner, new(p.Id, product.Version, p.Sku, "Leche actualizada",
            p.DepartmentId, p.Kind, p.StockUnit, p.PurchaseUnit, p.SaleUnit, p.Barcodes))).Status);
        Assert.AreEqual(0, (await sourcing.CompareAsync(owner, p.Id, 2m, today)).Value!.Count);
        Assert.AreEqual(InventoryStatus.VersionConflict, (await sourcing.RecordAsync(owner, first with { Id = Guid.NewGuid(), Reference = "OLD" })).Status);
    }

    /// <summary>Suggests replenishment from stock plus outstanding orders, never creating a new order or ignoring incompatible pending units.</summary>
    [TestMethod]
    public async Task ReplenishmentIncludesIncomingAndBlocksIncompatibleOrders()
    {
        var (identity, catalog, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id, 2m))).Value!;
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(Guid.NewGuid(), order.Id, [new(order.Lines.Single().Id, 1m)], default))).Status);
        var sourcing = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        var suggestion = (await sourcing.SuggestAsync(owner, product.Product.Id, 30m, 50m, 1m)).Value!;
        Assert.AreEqual(12m, suggestion.OnHand);
        Assert.AreEqual(12m, suggestion.Incoming);
        Assert.AreEqual(24m, suggestion.Position);
        Assert.AreEqual(3m, suggestion.PurchaseQuantity);
        Assert.AreEqual(60m, suggestion.ProjectedStock);
        Assert.AreEqual(0m, (await sourcing.SuggestAsync(owner, product.Product.Id, 20m, 50m, 1m)).Value!.PurchaseQuantity);
        Assert.AreEqual(InventoryStatus.Invalid, (await sourcing.SuggestAsync(owner, product.Product.Id, 50m, 20m, 1m)).Status);
        Assert.AreEqual(1, (await service.ListOrdersAsync(owner)).Value!.Count);
        Assert.AreEqual(1, (await store.GetPendingAsync(scope)).Count);
        var p = product.Product;
        var newBox = UnitOfMeasure.Create("caja", QuantityDimension.Piece, 6m);
        Assert.AreEqual(CatalogStatus.Success, (await catalog.SaveAsync(owner, new(p.Id, product.Version, p.Sku, p.Name,
            p.DepartmentId, p.Kind, p.StockUnit, newBox, p.SaleUnit, p.Barcodes))).Status);
        var blocked = (await sourcing.SuggestAsync(owner, p.Id, 30m, 50m, 1m)).Value!;
        Assert.IsTrue(blocked.RequiresReview);
        Assert.AreEqual(0m, blocked.PurchaseQuantity);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await sourcing.SuggestAsync(cashier.Token, p.Id, 30m, 50m, 1m)).Status);
    }

    /// <summary>Withdraws a supplier offer with actor and reason, preserves its history and prevents further selection.</summary>
    [TestMethod]
    public async Task WithdrawalExcludesOfferButRetainsItsAuditHistory()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var sourcing = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        var date = new DateOnly(2026, 11, 30);
        var draft = new SupplierOfferDraft(Guid.NewGuid(), product.Product.Id, product.Version, supplier.Id,
            "Q-01", 240m, 1m, date, date.AddDays(30), 2);
        Assert.AreEqual(InventoryStatus.Success, (await sourcing.RecordAsync(owner, draft)).Status);
        Assert.AreEqual(1, (await sourcing.CompareAsync(owner, product.Product.Id, 1m, date)).Value!.Count);
        Assert.AreEqual(InventoryStatus.Invalid, (await sourcing.WithdrawAsync(owner, draft.Id, "")).Status);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await sourcing.WithdrawAsync(cashier.Token, draft.Id, "Retirada")).Status);
        Assert.AreEqual(InventoryStatus.Success, (await sourcing.WithdrawAsync(owner, draft.Id, "Proveedor retiró oferta")).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await sourcing.WithdrawAsync(owner, draft.Id, "Proveedor retiró oferta")).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await sourcing.WithdrawAsync(owner, draft.Id, "Otro motivo")).Status);
        Assert.AreEqual(0, (await sourcing.CompareAsync(owner, product.Product.Id, 1m, date)).Value!.Count);
        var archived = (await sourcing.ListAsync(owner, product.Product.Id)).Value!.Single();
        Assert.AreEqual("Proveedor retiró oferta", archived.WithdrawalReason);
        Assert.IsNotNull(archived.WithdrawnAtUtc);
        Assert.IsNotNull(archived.WithdrawnBy);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await sourcing.RecordAsync(owner, draft)).Status);
        Assert.AreEqual(0, (await sourcing.CompareAsync(owner, product.Product.Id, 1m, date)).Value!.Count);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Prevents another tenant from reading, withdrawing or creating offers for foreign products and suppliers.</summary>
    [TestMethod]
    public async Task SupplierSourcingRejectsCrossTenantAccess()
    {
        var (identity, _, service, store, owner, _, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var sourcing = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        var date = new DateOnly(2026, 11, 30);
        var draft = new SupplierOfferDraft(Guid.NewGuid(), product.Product.Id, product.Version, supplier.Id, "Q-01", 240m, 1m, date, date, 0);
        Assert.AreEqual(InventoryStatus.Success, (await sourcing.RecordAsync(owner, draft)).Status);
        var otherIdentity = new LocalIdentityStore(Path.Combine(folder, "other-sourcing.db"));
        await otherIdentity.InitializeAsync();
        Assert.IsTrue(await otherIdentity.ProvisionAsync(new("Other", "Other", "other", Password)));
        var other = (await otherIdentity.LoginAsync("other", Password)).Session!;
        var foreign = new SupplierSourcingService(otherIdentity, new LocalSupplierSourcing(store));
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.ListAsync(other.Token, draft.ProductId)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.CompareAsync(other.Token, draft.ProductId, 1m, date)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.RecordAsync(other.Token, draft)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.WithdrawAsync(other.Token, draft.Id, "Foreign")).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.SuggestAsync(other.Token, draft.ProductId, 1m, 2m, 1m)).Status);
        Assert.AreEqual(1, (await sourcing.CompareAsync(owner, draft.ProductId, 1m, date)).Value!.Count);
    }

    /// <summary>Registers supplier relationships independently of quotations and restricts reads and writes to the branch.</summary>
    [TestMethod]
    public async Task ProductSupplierLinksExistWithoutQuotesAndAreIdempotent()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var a = (await service.CreateSupplierAsync(owner, Supplier("Proveedor A"))).Value!;
        var b = (await service.CreateSupplierAsync(owner, Supplier("Proveedor B"))).Value!;
        var procurement = new ProcurementService(identity, new LocalProcurement(store));
        var link = new ProductSupplierDraft(product.Product.Id, a.Id, "A-LECHE");
        Assert.AreEqual(InventoryStatus.Success, (await procurement.LinkAsync(owner, link)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await procurement.LinkAsync(owner, link)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.LinkAsync(owner, link with { SupplierSku = "OTHER" })).Status);
        Assert.AreEqual(InventoryStatus.Success, (await procurement.LinkAsync(owner, new(product.Product.Id, b.Id, null))).Status);
        Assert.AreEqual(2, (await procurement.ListLinksAsync(owner, product.Product.Id)).Value!.Count);
        Assert.AreEqual(0, (await new SupplierSourcingService(identity, new LocalSupplierSourcing(store)).ListAsync(owner, product.Product.Id)).Value!.Count);
        Assert.AreEqual(0, (await service.ListOrdersAsync(owner)).Value!.Count);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await procurement.LinkAsync(cashier.Token, link)).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await procurement.ListLinksAsync(cashier.Token, product.Product.Id)).Status);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        Assert.AreEqual(2, (await new ProcurementService(identity, new LocalProcurement(reopened)).ListLinksAsync(owner, product.Product.Id)).Value!.Count);
    }

    /// <summary>Creates a draft request with frozen product version and candidates, releases it explicitly and keeps terminal states audited.</summary>
    [TestMethod]
    public async Task ProcurementRequestRequiresExplicitReleaseAndNeverCreatesOrder()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var a = (await service.CreateSupplierAsync(owner, Supplier("Proveedor A"))).Value!;
        var b = (await service.CreateSupplierAsync(owner, Supplier("Proveedor B"))).Value!;
        var procurement = new ProcurementService(identity, new LocalProcurement(store));
        var draft = new ProcurementRequestDraft(Guid.NewGuid(), product.Product.Id, product.Version, 2m,
            new DateOnly(2026, 12, 5), "Reponer anaquel", [a.Id,b.Id]);
        Assert.AreEqual(InventoryStatus.NotFound, (await procurement.CreateAsync(owner, draft)).Status);
        await procurement.LinkAsync(owner, new(product.Product.Id, a.Id, null));
        await procurement.LinkAsync(owner, new(product.Product.Id, b.Id, null));
        var created = await procurement.CreateAsync(owner, draft);
        Assert.AreEqual(InventoryStatus.Success, created.Status);
        Assert.AreEqual(ProcurementRequestStatus.Draft, created.Value!.Status);
        Assert.AreEqual(12m, created.Value.PurchaseFactorToStock);
        Assert.AreEqual(2, created.Value.Suppliers.Count);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await procurement.CreateAsync(owner, draft with { SupplierIds = [b.Id,a.Id] })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.CreateAsync(owner, draft with { Quantity = 3m })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Closed, "Prematura")).Status);
        Assert.AreEqual(InventoryStatus.Success, (await procurement.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Released, "Solicitar precios")).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await procurement.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Released, "Solicitar precios")).Status);
        Assert.AreEqual(InventoryStatus.Success, (await procurement.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Closed, "Comparación realizada")).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Released, "Reabrir")).Status);
        var list = (await procurement.ListRequestsAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(ProcurementRequestStatus.Closed, list.Single().Status);
        Assert.AreEqual("Comparación realizada", list.Single().CompletionReason);
        Assert.IsNotNull(list.Single().ReleasedBy);
        Assert.IsNotNull(list.Single().CompletedBy);
        Assert.AreEqual(0, (await service.ListOrdersAsync(owner)).Value!.Count);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Associates actual offers only from invited suppliers to a released requisition and compares eligible replies.</summary>
    [TestMethod]
    public async Task RequestComparisonIncludesOnlyLinkedEligibleReplies()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var a = (await service.CreateSupplierAsync(owner, Supplier("Proveedor A"))).Value!;
        var b = (await service.CreateSupplierAsync(owner, Supplier("Proveedor B"))).Value!;
        var c = (await service.CreateSupplierAsync(owner, Supplier("Proveedor C"))).Value!;
        var procurement = new ProcurementService(identity, new LocalProcurement(store));
        var source = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        var today = new DateOnly(2026, 11, 30);
        await procurement.LinkAsync(owner, new(product.Product.Id, a.Id, null));
        await procurement.LinkAsync(owner, new(product.Product.Id, b.Id, null));
        var request = new ProcurementRequestDraft(Guid.NewGuid(), product.Product.Id, product.Version, 2m,
            today.AddDays(5), "Reponer", [a.Id,b.Id]);
        Assert.AreEqual(InventoryStatus.Success, (await procurement.CreateAsync(owner, request)).Status);
        var quote = new SupplierOfferDraft(Guid.NewGuid(), product.Product.Id, product.Version, a.Id, "Q-A", 240m, 1m,
            today, today.AddDays(10), 2);
        var bQuote = quote with { Id = Guid.NewGuid(), SupplierId = b.Id, Reference = "Q-B", UnitCost = 216m };
        var cQuote = quote with { Id = Guid.NewGuid(), SupplierId = c.Id, Reference = "Q-C", UnitCost = 100m };
        var unlinked = quote with { Id = Guid.NewGuid(), Reference = "OTHER", UnitCost = 50m };
        foreach (var offer in new[] { quote, bQuote, cQuote, unlinked })
            Assert.AreEqual(InventoryStatus.Success, (await source.RecordAsync(owner, offer)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.AttachOfferAsync(owner, request.Id, quote.Id)).Status);
        await procurement.TransitionAsync(owner, request.Id, ProcurementRequestStatus.Released, "Solicitar");
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.AttachOfferAsync(owner, request.Id, cQuote.Id)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await procurement.AttachOfferAsync(owner, request.Id, quote.Id)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await procurement.AttachOfferAsync(owner, request.Id, quote.Id)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await procurement.AttachOfferAsync(owner, request.Id, bQuote.Id)).Status);
        var replies = (await procurement.CompareRepliesAsync(owner, request.Id, today)).Value!;
        Assert.AreEqual(2, replies.Count);
        Assert.AreEqual(bQuote.Id, replies[0].Id);
        Assert.AreEqual(quote.Id, replies[1].Id);
        await source.WithdrawAsync(owner, bQuote.Id, "Retirada");
        Assert.AreEqual(quote.Id, (await procurement.CompareRepliesAsync(owner, request.Id, today)).Value!.Single().Id);
        Assert.AreEqual(0, (await procurement.CompareRepliesAsync(owner, request.Id, today.AddDays(11))).Value!.Count);
        await procurement.TransitionAsync(owner, request.Id, ProcurementRequestStatus.Closed, "Revisada");
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.AttachOfferAsync(owner, request.Id, unlinked.Id)).Status);
        var archived = (await procurement.ListRepliesAsync(owner, request.Id)).Value!;
        Assert.AreEqual(2, archived.Count);
        Assert.IsNotNull(archived.Single(x => x.Offer.Id == bQuote.Id).Offer.WithdrawnAtUtc);
        Assert.IsTrue(archived.All(x => x.RecordedBy != Guid.Empty));
        Assert.AreEqual(InventoryStatus.Conflict, (await procurement.CompareRepliesAsync(owner, request.Id, today)).Status);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        Assert.AreEqual(2, (await new ProcurementService(identity, new LocalProcurement(reopened)).ListRepliesAsync(owner, request.Id)).Value!.Count);
        Assert.AreEqual(0, (await service.ListOrdersAsync(owner)).Value!.Count);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Rejects foreign access and stale release, but permits audited cancellation of an obsolete draft.</summary>
    [TestMethod]
    public async Task ProcurementRejectsForeignAccessAndStaleRelease()
    {
        var (identity, catalog, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var p = new ProcurementService(identity, new LocalProcurement(store));
        var source = new SupplierSourcingService(identity, new LocalSupplierSourcing(store));
        var today = new DateOnly(2026, 11, 30);
        var link = new ProductSupplierDraft(product.Product.Id, supplier.Id, "EXT");
        Assert.AreEqual(InventoryStatus.Success, (await p.LinkAsync(owner, link)).Status);
        var draft = new ProcurementRequestDraft(Guid.NewGuid(), product.Product.Id, product.Version, 1m, today.AddDays(7), "Reposición", [supplier.Id]);
        Assert.AreEqual(InventoryStatus.Success, (await p.CreateAsync(owner, draft)).Status);
        var offer = new SupplierOfferDraft(Guid.NewGuid(), product.Product.Id, product.Version, supplier.Id,
            "Q-01", 240m, 1m, today, today.AddDays(7), 2);
        Assert.AreEqual(InventoryStatus.Success, (await source.RecordAsync(owner, offer)).Status);
        var foreignIdentity = new LocalIdentityStore(Path.Combine(folder, "other-procurement.db"));
        await foreignIdentity.InitializeAsync();
        await foreignIdentity.ProvisionAsync(new("Other", "Other", "other", Password));
        var other = (await foreignIdentity.LoginAsync("other", Password)).Session!;
        var foreign = new ProcurementService(foreignIdentity, new LocalProcurement(store));
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.LinkAsync(other.Token, link)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.ListLinksAsync(other.Token, draft.ProductId)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.CreateAsync(other.Token, draft)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.ListRequestsAsync(other.Token, draft.ProductId)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.TransitionAsync(other.Token, draft.Id, ProcurementRequestStatus.Released, "Foreign")).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.AttachOfferAsync(other.Token, draft.Id, offer.Id)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.CompareRepliesAsync(other.Token, draft.Id, today)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.ListRepliesAsync(other.Token, draft.Id)).Status);
        var entry = product.Product;
        Assert.AreEqual(CatalogStatus.Success, (await catalog.SaveAsync(owner, new(entry.Id, product.Version, entry.Sku,
            "Leche modificada", entry.DepartmentId, entry.Kind, entry.StockUnit, entry.PurchaseUnit, entry.SaleUnit, entry.Barcodes))).Status);
        Assert.AreEqual(InventoryStatus.VersionConflict, (await p.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Released, "Liberar")).Status);
        Assert.AreEqual(InventoryStatus.Success, (await p.TransitionAsync(owner, draft.Id, ProcurementRequestStatus.Cancelled, "Versión anterior")).Status);
        Assert.AreEqual(ProcurementRequestStatus.Cancelled, (await p.ListRequestsAsync(owner, draft.ProductId)).Value!.Single().Status);
        Assert.AreEqual(0, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Returns merchandise against its original receipt without rewriting receipt or stock history, and rejects replay changes.</summary>
    [TestMethod]
    public async Task SupplierReturnIsReceiptBoundAndIdempotent()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id))).Value!;
        var receipt = Guid.NewGuid();
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(receipt, order.Id, [new(order.Lines[0].Id, 1m)], default))).Status);
        var returns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        var command = new SupplierReturnDraft(Guid.NewGuid(), receipt, order.Lines[0].Id, .5m, "Mercancía dañada");
        var result = await returns.RecordAsync(owner, command);
        Assert.AreEqual(InventoryStatus.Success, result.Status);
        Assert.AreEqual(6m, result.Value!.StockQuantity);
        Assert.AreEqual(120m, result.Value.NetAmount);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await returns.RecordAsync(owner, command)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await returns.RecordAsync(owner, command with { Quantity = .25m })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await returns.RecordAsync(owner, command with { Id = Guid.NewGuid(), Quantity = .75m })).Status);
        Assert.AreEqual(InventoryStatus.Invalid, (await returns.RecordAsync(owner, command with { Id = Guid.NewGuid(), Quantity = .01m })).Status);
        Assert.AreEqual(6m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1m, (await service.ListOrdersAsync(owner)).Value!.Single().Lines[0].ReceivedQuantity);
        Assert.AreEqual(240m, (await service.ListReceiptsAsync(owner, order.Id)).Value!.Single().NetTotal);
        var ledger = (await service.GetLedgerAsync(owner, product.Product.Id)).Value!;
        Assert.AreEqual(-6m, ledger.Single(x => x.Kind == InventoryMovementKind.PurchaseReturn).QuantityDelta);
        Assert.AreEqual(2, (await store.GetPendingAsync(scope)).Count);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await returns.RecordAsync(cashier.Token, command)).Status);
        Assert.AreEqual(InventoryStatus.Denied, (await returns.ListAsync(cashier.Token, receipt)).Status);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        Assert.AreEqual(command.Id, (await new SupplierReturnService(identity, new LocalSupplierReturns(reopened))
            .ListAsync(owner, receipt)).Value!.Single().Id);
        Assert.AreEqual(InventoryStatus.Success, (await service.AdjustAsync(owner, new(Guid.NewGuid(), product.Product.Id,
            product.Version, InventoryMovementKind.AdjustmentOut, 6m, null, "Synthetic consumption", default))).Status);
        Assert.AreEqual(InventoryStatus.InsufficientStock, (await returns.RecordAsync(owner, command with { Id = Guid.NewGuid(), Quantity = .5m })).Status);
        Assert.AreEqual(1, (await returns.ListAsync(owner, receipt)).Value!.Count);
    }

    /// <summary>Applies an explicitly confirmed supplier credit only once, without modifying the original invoice, payments or inventory.</summary>
    [TestMethod]
    public async Task SupplierCreditRequiresOriginalReturnAndCapsOutstandingBalance()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id))).Value!;
        var receipt = Guid.NewGuid();
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(receipt, order.Id, [new(order.Lines[0].Id, 1m)], default))).Status);
        var accounting = new SupplierPayableService(identity, new LocalSupplierPayables(store));
        var returns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        var today = new DateOnly(2026, 11, 30);
        var bill = new SupplierPayableDraft(Guid.NewGuid(), receipt, "INV-01", today, today.AddDays(30), 240m);
        Assert.AreEqual(InventoryStatus.Success, (await accounting.RecordAsync(owner, bill)).Status);
        var command = new SupplierReturnDraft(Guid.NewGuid(), receipt, order.Lines[0].Id, .5m, "Dañada");
        var credit = new SupplierCreditDraft(Guid.NewGuid(), bill.Id, command.Id, "NC-01", today, 120m);
        Assert.AreEqual(InventoryStatus.NotFound, (await accounting.CreditAsync(owner, credit)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await returns.RecordAsync(owner, command)).Status);
        Assert.AreEqual(240m, (await accounting.ListAsync(owner)).Value!.Single().Balance);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.CreditAsync(owner, credit with { Amount = 119m })).Status);
        var paid = new SupplierPaymentDraft(Guid.NewGuid(), bill.Id, 100m, today, "Transferencia", "P-01");
        Assert.AreEqual(InventoryStatus.Success, (await accounting.PayAsync(owner, paid)).Status);
        var credited = await accounting.CreditAsync(owner, credit);
        Assert.AreEqual(InventoryStatus.Success, credited.Status);
        Assert.AreEqual(240m, credited.Value!.NetAmount);
        Assert.AreEqual(100m, credited.Value.Paid);
        Assert.AreEqual(120m, credited.Value.Credited);
        Assert.AreEqual(20m, credited.Value.Balance);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await accounting.CreditAsync(owner, credit)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.CreditAsync(owner, credit with { Id = Guid.NewGuid(), Reference = "NC-02" })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.PayAsync(owner, paid with { Id = Guid.NewGuid(), Amount = 21m, Reference = "P-02" })).Status);
        var second = command with { Id = Guid.NewGuid(), Quantity = .5m };
        Assert.AreEqual(InventoryStatus.Success, (await returns.RecordAsync(owner, second)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.CreditAsync(owner, credit with { Id = Guid.NewGuid(), ReturnId = second.Id, Reference = "NC-03" })).Status);
        Assert.AreEqual(20m, (await accounting.ListAsync(owner)).Value!.Single().Balance);
        Assert.AreEqual(0m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(3, (await store.GetPendingAsync(scope)).Count);
        Assert.IsTrue(await identity.CreateUserAsync(owner, new("cashier", Password, LocalRole.Cashier)));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.AreEqual(InventoryStatus.Denied, (await accounting.CreditAsync(cashier.Token, credit)).Status);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        Assert.AreEqual(120m, (await new SupplierPayableService(identity, new LocalSupplierPayables(reopened)).ListAsync(owner)).Value!.Single().Credited);
    }

    /// <summary>Preserves cent rounding across multiple returns and rejects foreign or stale catalog references.</summary>
    [TestMethod]
    public async Task SupplierReturnsRoundCumulativelyAndRejectForeignOrStaleReferences()
    {
        var (identity, catalog, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id, 1m, 10.01m))).Value!;
        var receipt = Guid.NewGuid();
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(receipt, order.Id, [new(order.Lines[0].Id, 1m)], default))).Status);
        var returns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        var command = new SupplierReturnDraft(Guid.NewGuid(), receipt, order.Lines[0].Id, .25m, "Synthetic");
        var otherIdentity = new LocalIdentityStore(Path.Combine(folder, "other-returns.db"));
        await otherIdentity.InitializeAsync();
        await otherIdentity.ProvisionAsync(new("Other", "Other", "other", Password));
        var other = (await otherIdentity.LoginAsync("other", Password)).Session!;
        var foreign = new SupplierReturnService(otherIdentity, new LocalSupplierReturns(store));
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.RecordAsync(other.Token, command)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await foreign.ListAsync(other.Token, receipt)).Status);
        for (var i = 0; i < 4; i++)
            Assert.AreEqual(InventoryStatus.Success, (await returns.RecordAsync(owner, command with { Id = Guid.NewGuid() })).Status);
        var history = (await returns.ListAsync(owner, receipt)).Value!;
        Assert.AreEqual(4, history.Count);
        Assert.AreEqual(10.01m, history.Sum(x => x.NetAmount));
        Assert.AreEqual(0m, (await service.GetStockAsync(owner, product.Product.Id)).Value!.Quantity);
        var second = (await service.CreateOrderAsync(owner, Order(product, supplier.Id, 1m))).Value!;
        var secondReceipt = Guid.NewGuid();
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(secondReceipt, second.Id, [new(second.Lines[0].Id, 1m)], default))).Status);
        var p = product.Product;
        Assert.AreEqual(CatalogStatus.Success, (await catalog.SaveAsync(owner, new(p.Id, product.Version, p.Sku, "Leche actualizada",
            p.DepartmentId, p.Kind, p.StockUnit, p.PurchaseUnit, p.SaleUnit, p.Barcodes))).Status);
        Assert.AreEqual(InventoryStatus.VersionConflict, (await returns.RecordAsync(owner,
            new(Guid.NewGuid(), secondReceipt, second.Lines[0].Id, .25m, "Versión anterior"))).Status);
        Assert.AreEqual(12m, (await service.GetStockAsync(owner, p.Id)).Value!.Quantity);
        Assert.AreEqual(6, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Reconciles multiple receipts exactly once and applies a return credit from any included receipt.</summary>
    [TestMethod]
    public async Task MultiReceiptPayableRejectsOverlapAndAcceptsSecondaryReturnCredit()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var supplier = (await service.CreateSupplierAsync(owner, Supplier())).Value!;
        var order = (await service.CreateOrderAsync(owner, Order(product, supplier.Id))).Value!;
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        foreach (var id in new[] { first, second })
            Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
                new(id, order.Id, [new(order.Lines[0].Id, 1m)], default))).Status);
        var accounting = new SupplierPayableService(identity, new LocalSupplierPayables(store));
        var today = new DateOnly(2026, 12, 1);
        var bill = new SupplierPayableDraft(Guid.NewGuid(), first, "MULTI-01", today, today.AddDays(30), 480m, [second]);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner, bill with { NetAmount = 479m })).Status);
        Assert.AreEqual(InventoryStatus.Invalid, (await accounting.RecordAsync(owner, bill with { AdditionalReceiptIds = [first] })).Status);
        Assert.AreEqual(InventoryStatus.Success, (await accounting.RecordAsync(owner, bill)).Status);
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await accounting.RecordAsync(owner, bill)).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner, bill with { AdditionalReceiptIds = [], NetAmount = 240m })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner,
            new(Guid.NewGuid(), second, "OTHER", today, today, 240m))).Status);
        var returns = new SupplierReturnService(identity, new LocalSupplierReturns(store));
        var returned = new SupplierReturnDraft(Guid.NewGuid(), second, order.Lines[0].Id, .5m, "Synthetic return");
        Assert.AreEqual(InventoryStatus.Success, (await returns.RecordAsync(owner, returned)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await accounting.CreditAsync(owner,
            new(Guid.NewGuid(), bill.Id, returned.Id, "NC-MULTI", today, 120m))).Status);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        var account = (await new SupplierPayableService(identity, new LocalSupplierPayables(reopened)).ListAsync(owner)).Value!.Single();
        Assert.AreEqual(360m, account.Balance);
        CollectionAssert.AreEquivalent(new[] { first, second }, account.ReceiptIds.ToArray());
        Assert.AreEqual(3, (await store.GetPendingAsync(scope)).Count);
    }

    /// <summary>Backfills single-receipt invoices on upgrade and rejects cross-supplier or nonexistent receipt allocations.</summary>
    [TestMethod]
    public async Task PayableAllocationMigrationPreservesLegacyDebtAndRejectsMixedSuppliers()
    {
        var (identity, _, service, store, owner, scope, product) = await Setup();
        var a = (await service.CreateSupplierAsync(owner, Supplier("Proveedor A"))).Value!;
        var b = (await service.CreateSupplierAsync(owner, Supplier("Proveedor B"))).Value!;
        var orderA = (await service.CreateOrderAsync(owner, Order(product, a.Id))).Value!;
        var orderB = (await service.CreateOrderAsync(owner, Order(product, b.Id))).Value!;
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var foreignSupplier = Guid.NewGuid();
        foreach (var id in new[] { first, second })
            Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
                new(id, orderA.Id, [new(orderA.Lines[0].Id, 1m)], default))).Status);
        Assert.AreEqual(InventoryStatus.Success, (await service.ReceiveAsync(owner,
            new(foreignSupplier, orderB.Id, [new(orderB.Lines[0].Id, 1m)], default))).Status);
        var accounting = new SupplierPayableService(identity, new LocalSupplierPayables(store));
        var today = new DateOnly(2026, 12, 1);
        var legacy = new SupplierPayableDraft(Guid.NewGuid(), first, "LEGACY", today, today, 240m);
        Assert.AreEqual(InventoryStatus.Success, (await accounting.RecordAsync(owner, legacy)).Status);
        Assert.AreEqual(InventoryStatus.Success, (await accounting.PayAsync(owner,
            new(Guid.NewGuid(), legacy.Id, 100m, today, "Transferencia", "P-LEGACY"))).Status);
        var options = new DbContextOptionsBuilder<LocalDbContext>()
            .UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                { DataSource = Path.Combine(folder, "store.db"), Pooling = false, ForeignKeys = true }.ToString()).Options;
        await using (var previous = new LocalDbContext(options))
            await previous.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().MigrateAsync("20261130091000_AddSupplierCredits");
        await store.InitializeAsync();
        var restored = (await accounting.ListAsync(owner)).Value!.Single();
        Assert.AreEqual(140m, restored.Balance);
        Assert.AreEqual(first, restored.ReceiptIds.Single());
        Assert.AreEqual(InventoryStatus.AlreadyRecorded, (await accounting.RecordAsync(owner, legacy)).Status);
        var bill = new SupplierPayableDraft(Guid.NewGuid(), second, "MULTI-B", today, today, 480m, [foreignSupplier]);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner, bill)).Status);
        Assert.AreEqual(InventoryStatus.NotFound, (await accounting.RecordAsync(owner, bill with { AdditionalReceiptIds = [Guid.NewGuid()] })).Status);
        Assert.AreEqual(InventoryStatus.Conflict, (await accounting.RecordAsync(owner, bill with { AdditionalReceiptIds = [first] })).Status);
        Assert.AreEqual(1, (await accounting.ListAsync(owner)).Value!.Count);
        Assert.AreEqual(3, (await store.GetPendingAsync(scope)).Count);
    }
}
