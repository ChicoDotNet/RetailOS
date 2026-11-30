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
    [TestMethod]
    public async Task MixedPaymentPersistsReferencesAndOnlyCashEntersDrawer()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var cmd = new CheckoutCommand(cart.Id, cart.ListId, cart.Lines, 100m,
            [new(TenderKind.Card, 100m, "TEST-001"), new(TenderKind.Cash, 100m)]);
        var result = await checkout.CommitAsync(s.Token, cmd);
        Assert.AreEqual(CheckoutStatus.Success, result.Status);
        Assert.AreEqual(65m, result.Receipt!.Change);
        Assert.AreEqual(2, result.Receipt.Tenders!.Count);
        Assert.AreEqual(535m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(CheckoutStatus.AlreadyRecorded, (await checkout.CommitAsync(s.Token, cmd)).Status);
        var duplicate = cmd with { SaleId = Guid.NewGuid(), Tenders = [new(TenderKind.Transfer, 100, "test-001"), new(TenderKind.Cash, 100)] };
        Assert.AreEqual(CheckoutStatus.ReferenceAlreadyUsed, (await checkout.CommitAsync(s.Token, duplicate)).Status);
        var refunds = new RefundService(identity, new LocalRefunds(store));
        Assert.AreEqual(RefundStatus.UnsupportedPayment, (await refunds.CommitAsync(s.Token,
            new(Guid.NewGuid(), cmd.SaleId, "Prueba", true))).Status);
        Assert.AreEqual(535m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(1.25m, (await inv.GetStockAsync(s.Token, p.Product.Id)).Value!.Quantity);
        Assert.AreEqual(1, (await checkout.PendingAsync(s.Token)).Count);
    }

    [TestMethod]
    public async Task ElectronicPaymentRejectsRealReferencesAndMismatchAndAllowsZeroCash()
    {
        var (identity, store, s, inv, shifts, p, cart) = await Setup();
        await shifts.OpenAsync(s.Token, Guid.NewGuid(), 500);
        var checkout = new CheckoutService(identity, new LocalCheckout(store));
        var cmd = new CheckoutCommand(cart.Id, cart.ListId, cart.Lines, 0m,
            [new(TenderKind.Transfer, 135m, "TEST-TRANSFER-01")]);
        Assert.AreEqual(CheckoutStatus.Invalid, (await checkout.CommitAsync(s.Token, cmd with { CashReceived = 1m })).Status);
        Assert.AreEqual(CheckoutStatus.Invalid, (await checkout.CommitAsync(s.Token, cmd with { Tenders = [new(TenderKind.Card, 135, "4111111111111111")] })).Status);
        Assert.AreEqual(CheckoutStatus.Invalid, (await checkout.CommitAsync(s.Token, cmd with { Tenders = [new(TenderKind.Transfer, 136, "TEST-OVER")] })).Status);
        Assert.AreEqual(CheckoutStatus.Success, (await checkout.CommitAsync(s.Token, cmd)).Status);
        Assert.AreEqual(500m, (await shifts.CurrentAsync(s.Token)).Value!.Expected);
        Assert.AreEqual(0m, (await checkout.PendingAsync(s.Token)).Single().Change);
    }
}
