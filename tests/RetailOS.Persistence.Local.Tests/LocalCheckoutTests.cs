using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Inventory;
using RetailOS.Application.Pricing;
using RetailOS.Application.Sales;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Sales;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Inventory;
using RetailOS.Persistence.Local.Pricing;
using RetailOS.Persistence.Local.Sales;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalCheckoutTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-checkout-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic checkout owner passphrase";
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private async Task<(LocalIdentityStore Identity, LocalStore Store, AuthenticatedSession Session, InventoryPurchasingService Inventory,
        CashShiftService Shifts, ProductEntry Product, CartSnapshot Cart)> Setup()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var session = (await identity.LoginAsync("owner", Password)).Session!;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var import = new CatalogImportService(identity, new LocalCatalogImport(store));
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(session.Token, new("123", "Jamón", "Cremería", "kg", 120, 180))).Status);
        var product = (await catalog.SearchAsync(session.Token, "123")).Value!.Single();
        var inventory = new InventoryPurchasingService(identity, new LocalInventoryPurchasing(store));
        Assert.AreEqual(InventoryStatus.Success, (await inventory.AdjustAsync(session.Token,
            new(Guid.NewGuid(), product.Product.Id, product.Version, InventoryMovementKind.Opening, 2m, 120m, "Inicial", default))).Status);
        var shifts = new CashShiftService(identity, new LocalCashShifts(store));
        var list = (await prices.ListsAsync(session.Token)).Value!.Single();
        var pos = new PosSession(identity, catalog, prices, session.Token);
        await pos.OpenAsync(list.Id);
        var cart = (await pos.AddCodeAsync("123", .75m)).Cart!;
        return (identity, store, session, inventory, shifts, product, cart);
    }

    /// <summary>Verifies: Checkout Persists Cash Stock Receipt And Replays Without Duplication.</summary>
    [TestMethod]
    public async Task CheckoutPersistsCashStockReceiptAndReplaysWithoutDuplication()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var cmd = new CheckoutCommand(cart.Id, cart.ListId, cart.Lines, 200m);
        Assert.AreEqual(CheckoutStatus.NoOpenShift, (await checkout.CommitAsync(s.Token, cmd)).Status);
        var shift = Guid.NewGuid();
        await shifts.OpenAsync(s.Token, shift, 500);
        var result = await checkout.CommitAsync(s.Token, cmd);
        Assert.AreEqual(CheckoutStatus.Success, result.Status);
        Assert.AreEqual(135m, result.Receipt!.Total);
        Assert.AreEqual(65m, result.Receipt.Change);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(635m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(2, (await store.GetPendingAsync(s.Installation.Scope)).Count);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        checkout = new CheckoutService(identity, new LocalCheckout(reopened));
        Assert.AreEqual(CheckoutStatus.AlreadyRecorded, (await checkout.CommitAsync(s.Token, cmd)).Status);
        Assert.AreEqual(CheckoutStatus.Conflict, (await checkout.CommitAsync(s.Token, cmd with { CashReceived = 201m })).Status);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(635m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(1, (await checkout.PendingAsync(s.Token)).Count);
    }

    /// <summary>Verifies: Checkout Rejects Insufficient Cash Stock And Tampered Price Without Effects.</summary>
    [TestMethod]
    public async Task CheckoutRejectsInsufficientCashStockAndTamperedPriceWithoutEffects()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var cmd = new CheckoutCommand(cart.Id, cart.ListId, cart.Lines, 100m);
        Assert.AreEqual(CheckoutStatus.Invalid, (await checkout.CommitAsync(s.Token, cmd)).Status);
        var line = cart.Lines.Single();
        var altered = line with { Quote = line.Quote with { UnitPrice = 1m } };
        Assert.AreEqual(CheckoutStatus.PriceChanged, (await checkout.CommitAsync(s.Token, cmd with { CashReceived = 200, Lines = [altered] })).Status);
        var discounted = line with { Discount = 1m };
        Assert.AreEqual(CheckoutStatus.ApprovalRequired, (await checkout.CommitAsync(s.Token, cmd with { CashReceived = 200, Lines = [discounted] })).Status);
        var excessive = line with { Quote = line.Quote with { Quantity = 3m } };
        Assert.AreEqual(CheckoutStatus.InsufficientStock, (await checkout.CommitAsync(s.Token, cmd with { CashReceived = 600, Lines = [excessive] })).Status);
        Assert.AreEqual(CheckoutStatus.Denied, (await checkout.CommitAsync("invalid", cmd)).Status);
        Assert.AreEqual(2m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(500m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(1, (await store.GetPendingAsync(s.Installation.Scope)).Count);
        Assert.AreEqual(0, (await checkout.PendingAsync(s.Token)).Count);
    }
    /// <summary>Verifies: Failure On Later Line Rolls Back Earlier Stock And Events.</summary>
    [TestMethod]
    public async Task FailureOnLaterLineRollsBackEarlierStockAndEvents()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        var import = new CatalogImportService(identity, new LocalCatalogImport(store));
        Assert.AreEqual(CatalogStatus.Success, (await import.CreateQuickAsync(s.Token, new("456", "Queso", "Cremería", "kg", 100, 160))).Status);
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var pos = new PosSession(identity, catalog, prices, s.Token);
        await pos.OpenAsync(cart.ListId);
        await pos.AddCodeAsync("123", .75m);
        var two = (await pos.AddCodeAsync("456", 1m)).Cart!;
        Assert.AreEqual(2, two.Lines.Count);
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        Assert.AreEqual(CheckoutStatus.InsufficientStock, (await checkout.CommitAsync(s.Token,
            new(two.Id, two.ListId, two.Lines, 500))).Status);
        Assert.AreEqual(2m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(500m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(1, (await store.GetPendingAsync(s.Installation.Scope)).Count);
        Assert.AreEqual(0, (await checkout.PendingAsync(s.Token)).Count);
    }

    /// <summary>Verifies: Native Pos Completes Only Confirmed Cart And Preserves Held Cart.</summary>
    [TestMethod]
    public async Task NativePosCompletesOnlyConfirmedCartAndPreservesHeldCart()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var pos = new PosSession(identity, catalog, prices, s.Token);
        await pos.OpenAsync(cart.ListId);
        var held = (await pos.AddCodeAsync("123", .25m)).Cart!.Id;
        await pos.HoldAsync();
        var current = (await pos.AddCodeAsync("123", .75m)).Cart!;
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var rejected = await pos.CheckoutCashAsync(checkout, 200);
        Assert.AreEqual(CheckoutStatus.NoOpenShift, rejected.Checkout.Status);
        Assert.AreEqual(current.Id, rejected.Workspace.Cart!.Id);
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        var complete = await pos.CheckoutCashAsync(checkout, 200);
        Assert.AreEqual(CheckoutStatus.Success, complete.Checkout.Status);
        Assert.AreEqual(0, complete.Workspace.Cart!.Lines.Count);
        Assert.AreNotEqual(current.Id, complete.Workspace.Cart.Id);
        Assert.AreEqual(held, complete.Workspace.Cart.Held.Single());
        Assert.AreEqual(CheckoutStatus.Invalid, (await pos.CheckoutCashAsync(checkout, 200)).Checkout.Status);
        Assert.AreEqual(held, (await pos.ResumeAsync(held)).Cart!.Id);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1, (await checkout.PendingAsync(s.Token)).Count);
    }
    /// <summary>Verifies: Full Return Compensates Original Without Changing It And Replays Exactly Once.</summary>
    [TestMethod]
    public async Task FullReturnCompensatesOriginalWithoutChangingItAndReplaysExactlyOnce()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        var shiftId = Guid.NewGuid();
        await shifts.OpenAsync(s.Token, shiftId, 500);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var sale = (await checkout.CommitAsync(s.Token, new(cart.Id, cart.ListId, cart.Lines, 200))).Receipt!;
        var refunds = new RefundService(identity, new LocalRefunds(store));
        var command = new RefundCommand(Guid.NewGuid(), sale.SaleId, "Devolución de prueba", true);
        var returned = await refunds.CommitAsync(s.Token, command);
        Assert.AreEqual(RefundStatus.Success, returned.Status);
        Assert.AreEqual(135m, returned.Receipt!.Total);
        Assert.AreEqual(2m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(500m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(135m, (await shifts.CurrentAsync(s.Token)).Value!.CashRefunds);
        Assert.AreEqual(3, (await store.GetPendingAsync(s.Installation.Scope)).Count);
        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        refunds = new RefundService(identity, new LocalRefunds(reopened));
        Assert.AreEqual(RefundStatus.AlreadyRecorded, (await refunds.CommitAsync(s.Token, command)).Status);
        Assert.AreEqual(RefundStatus.Conflict, (await refunds.CommitAsync(s.Token, command with { Reason = "Otro" })).Status);
        Assert.AreEqual(RefundStatus.Conflict, (await refunds.CommitAsync(s.Token, command with { RefundId = Guid.NewGuid() })).Status);
        Assert.AreEqual(2m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(500m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(135m, (await checkout.PendingAsync(s.Token)).Single().Total);
        Assert.AreEqual(sale.SaleId, (await checkout.PendingAsync(s.Token)).Single().SaleId);
    }

    /// <summary>Verifies: Refund Requires Permission Available Cash And Original Open Shift.</summary>
    [TestMethod]
    public async Task RefundRequiresPermissionAvailableCashAndOriginalOpenShift()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        var shiftId = Guid.NewGuid();
        await shifts.OpenAsync(s.Token, shiftId, 0);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var sale = (await checkout.CommitAsync(s.Token, new(cart.Id, cart.ListId, cart.Lines, 200))).Receipt!;
        var refunds = new RefundService(identity, new LocalRefunds(store));
        var command = new RefundCommand(Guid.NewGuid(), sale.SaleId, "Prueba", false);
        await identity.CreateUserAsync(s.Token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(RefundStatus.Denied, (await refunds.CommitAsync(cashier, command)).Status);
        Assert.AreEqual(RefundStatus.Invalid, (await refunds.CommitAsync(s.Token, command with { Reason = "" })).Status);
        await shifts.MoveAsync(s.Token, new(Guid.NewGuid(), shiftId, -100, "Retiro"));
        Assert.AreEqual(RefundStatus.InsufficientCash, (await refunds.CommitAsync(s.Token, command)).Status);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        await shifts.CloseAsync(s.Token, shiftId, 35m);
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        Assert.AreEqual(RefundStatus.NoOpenOriginalShift, (await refunds.CommitAsync(s.Token, command)).Status);
    }

    /// <summary>Verifies: Refund Without Restock Preserves Stock And Original Sale.</summary>
    [TestMethod]
    public async Task RefundWithoutRestockPreservesStockAndOriginalSale()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var sale = (await checkout.CommitAsync(s.Token, new(cart.Id, cart.ListId, cart.Lines, 200))).Receipt!;
        var refunds = new RefundService(identity, new LocalRefunds(store));
        var returned = await refunds.CommitAsync(s.Token, new(Guid.NewGuid(), sale.SaleId, "Producto no revendible", false));
        Assert.AreEqual(RefundStatus.Success, returned.Status);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(500m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(2, (await store.GetPendingAsync(s.Installation.Scope)).Count);
    }

    /// <summary>Checks that two register sessions share branch stock but not shifts, receipts or sale replay authorization.</summary>
    [TestMethod]
    public async Task TwoRegistersShareStockWithoutSharingCashOrReceipts()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        Assert.IsNotNull(await identity.CreateRegisterAsync(s.Token, "CAJA-02", "Segunda"));
        var second = (await identity.LoginAtRegisterAsync("owner", Password, "CAJA-02")).Session!;
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 100);
        await shifts.OpenAsync(second.Token, Guid.NewGuid(), 200);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var first = new CheckoutCommand(cart.Id, cart.ListId, cart.Lines, 200m);
        Assert.AreEqual(CheckoutStatus.Success, (await checkout.CommitAsync(s.Token, first)).Status);
        Assert.AreEqual(CheckoutStatus.Denied, (await checkout.CommitAsync(second.Token, first)).Status);
        Assert.AreEqual(CheckoutStatus.Success, (await checkout.CommitAsync(second.Token, first with { SaleId = Guid.NewGuid() })).Status);
        Assert.AreEqual(.5m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(.5m, (await inv.GetStockAsync(second.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(CheckoutStatus.InsufficientStock, (await checkout.CommitAsync(second.Token, first with { SaleId = Guid.NewGuid() })).Status);
        Assert.AreEqual(235m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(335m, (await shifts.CurrentAsync(second.Token)).Value!.Expected);
        Assert.AreEqual(1, (await checkout.PendingAsync(s.Token)).Count);
        Assert.AreEqual(1, (await checkout.PendingAsync(second.Token)).Count);
    }

    /// <summary>Serializes simultaneous sales from two registers so shared branch stock never becomes negative or double-sold.</summary>
    [TestMethod]
    public async Task ConcurrentRegistersCannotOversellSharedStock()
    {
        var (identity, store, first, inv, shifts, product, cart) = await Setup();
        Assert.IsNotNull(await identity.CreateRegisterAsync(first.Token, "CAJA-02", "Segunda"));
        var second = (await identity.LoginAtRegisterAsync("owner", Password, "CAJA-02")).Session!;
        await shifts.OpenAsync(first.Token, Guid.NewGuid(), 500);
        await shifts.OpenAsync(second.Token, Guid.NewGuid(), 500);
        var catalog = new CatalogService(identity, new LocalCatalogRepository(store));
        var prices = new PriceBookService(identity, new LocalPriceBook(store));
        var firstPos = new PosSession(identity, catalog, prices, first.Token);
        var secondPos = new PosSession(identity, catalog, prices, second.Token);
        await firstPos.OpenAsync(cart.ListId);
        await secondPos.OpenAsync(cart.ListId);
        var firstCart = (await firstPos.AddCodeAsync("123", 1.25m)).Cart!;
        var secondCart = (await secondPos.AddCodeAsync("123", 1.25m)).Cart!;
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<CheckoutResult> Sell(string token, CartSnapshot snapshot)
        {
            await gate.Task;
            return await checkout.CommitAsync(token, new(snapshot.Id, snapshot.ListId, snapshot.Lines, 500m));
        }
        var a = Sell(first.Token, firstCart);
        var b = Sell(second.Token, secondCart);
        gate.SetResult();
        var results = await Task.WhenAll(a, b);
        Assert.AreEqual(1, results.Count(x => x.Status == CheckoutStatus.Success));
        Assert.AreEqual(1, results.Count(x => x.Status is CheckoutStatus.InsufficientStock or CheckoutStatus.Conflict));
        Assert.AreEqual(.75m, (await inv.GetStockAsync(first.Token, product.Product.Id)).Value!.Quantity);
        Assert.IsTrue((await inv.GetStockAsync(second.Token, product.Product.Id)).Value!.Quantity >= 0);
        Assert.AreEqual(1, (await checkout.PendingAsync(first.Token)).Count + (await checkout.PendingAsync(second.Token)).Count);
    }

    /// <summary>Reconciles an uncertain sale by its permanent ID after restart and blocks another user or register.</summary>
    [TestMethod]
    public async Task ReceiptLookupSurvivesRestartAndIsScopedToActorAndRegister()
    {
        var (identity, store, s, inv, shifts, product, cart) = await Setup();
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 100m);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var operation = new CheckoutCommand(cart.Id, cart.ListId, cart.Lines, 200m);
        var committed = await checkout.CommitAsync(s.Token, operation);
        Assert.AreEqual(CheckoutStatus.Success, committed.Status);
        Assert.IsNotNull(committed.Receipt);

        var reopened = new LocalStore(Path.Combine(folder, "store.db"));
        await reopened.InitializeAsync();
        checkout = new CheckoutService(identity, new LocalCheckout(reopened));
        identity.Logout(s.Token);
        var newToken = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var receipt = await checkout.FindReceiptAsync(newToken, operation.SaleId);
        Assert.IsNotNull(receipt);
        Assert.AreEqual(committed.Receipt.SaleId, receipt.SaleId);
        Assert.AreEqual(committed.Receipt.Total, receipt.Total);
        Assert.AreEqual(committed.Receipt.ShiftId, receipt.ShiftId);
        Assert.IsNull(await checkout.FindReceiptAsync(newToken, Guid.Empty));
        Assert.IsNull(await checkout.FindReceiptAsync(newToken, Guid.NewGuid()));
        Assert.IsNull(await checkout.FindReceiptAsync("unknown", operation.SaleId));
        Assert.IsNotNull(await identity.CreateRegisterAsync(newToken, "CAJA-02", "Secondary"));
        var otherRegister = (await identity.LoginAtRegisterAsync("owner", Password, "CAJA-02")).Session!;
        Assert.IsNull(await checkout.FindReceiptAsync(otherRegister.Token, operation.SaleId));
        Assert.IsTrue(await identity.CreateUserAsync(newToken, new("cashier", Password, LocalRole.Cashier)));
        var anotherActor = (await identity.LoginAsync("cashier", Password)).Session!;
        Assert.IsNull(await checkout.FindReceiptAsync(anotherActor.Token, operation.SaleId));

        Assert.AreEqual(1.25m, (await inv.GetStockAsync(newToken, product.Product.Id)).Value!.Quantity);
        Assert.AreEqual(235m, (await shifts.CurrentAsync(newToken)).Value!.Expected);
        Assert.AreEqual(1, (await checkout.PendingAsync(newToken)).Count);
        var shift = (await shifts.CurrentAsync(newToken)).Value!;
        Assert.AreEqual(CashShiftStatus.Success, (await shifts.CloseAsync(newToken, shift.Id, 235m)).Status);
        foreach (var movementEvent in await store.GetPendingAsync(s.Installation.Scope))
            Assert.IsTrue(await store.AcknowledgeAsync(s.Installation.Scope, movementEvent.MovementId));
        Assert.AreEqual(operation.SaleId, (await checkout.FindReceiptAsync(newToken, operation.SaleId))!.SaleId);
    }
}
