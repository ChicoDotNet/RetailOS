using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Sales;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class SaleCartTests
{
    private readonly Guid list = Guid.NewGuid();
    private CartQuote Quote(decimal quantity = 1m, decimal price = 25m, bool approval = false) =>
        new(Guid.NewGuid(), 1, list, Guid.NewGuid(), 1, "0001", "Bistec", "kg", quantity, price, approval);

    /// <summary>Verifies: Decimal Weighted Totals And Line Rounding Are Deterministic.</summary>
    [TestMethod]
    public void DecimalWeightedTotalsAndLineRoundingAreDeterministic()
    {
        var cart = new SaleCart(Guid.NewGuid(), list);
        var line = cart.SetQuote(Quote(.755m, 249m));
        Assert.AreEqual(188.00m, line.Gross);
        Assert.AreEqual(188.00m, cart.Total);
        cart.SetQuote(Quote(2m, 10.01m));
        Assert.AreEqual(208.02m, cart.Total);
        Assert.AreEqual(2, cart.Lines.Count);
    }

    /// <summary>Verifies: Requote Replaces Quantity And Price Snapshot And Clears Discount.</summary>
    [TestMethod]
    public void RequoteReplacesQuantityAndPriceSnapshotAndClearsDiscount()
    {
        var cart = new SaleCart(Guid.NewGuid(), list);
        var quote = Quote(1m, 100m);
        var first = cart.SetQuote(quote);
        cart.SetDiscount(first.Id, 10m);
        Assert.AreEqual(90m, cart.Total);
        var revised = cart.SetQuote(quote with { Quantity = 12m, UnitPrice = 80m, RuleId = Guid.NewGuid(), RuleVersion = 2 });
        Assert.AreEqual(first.Id, revised.Id);
        Assert.AreEqual(1, cart.Lines.Count);
        Assert.AreEqual(0m, revised.Discount);
        Assert.AreEqual(960m, cart.Total);
        Assert.AreEqual(2, revised.Quote.RuleVersion);
    }

    /// <summary>Verifies: Discounts And Low Margin Never Grant Approval.</summary>
    [TestMethod]
    public void DiscountsAndLowMarginNeverGrantApproval()
    {
        var cart = new SaleCart(Guid.NewGuid(), list);
        var first = cart.SetQuote(Quote(1m, 100m));
        Assert.IsFalse(cart.RequiresApproval);
        cart.SetDiscount(first.Id, 20m);
        Assert.AreEqual(80m, cart.Total);
        Assert.IsTrue(cart.RequiresApproval);
        cart.SetDiscount(first.Id, 0m);
        Assert.IsFalse(cart.RequiresApproval);
        var low = cart.SetQuote(Quote(1m, 50m, true));
        Assert.IsTrue(cart.RequiresApproval);
        Assert.IsTrue(cart.Remove(low.Id));
        Assert.IsFalse(cart.RequiresApproval);
        Assert.IsFalse(cart.Remove(low.Id));
    }

    /// <summary>Verifies: Invalid Quote And Discount Cannot Mutate Cart.</summary>
    [TestMethod]
    public void InvalidQuoteAndDiscountCannotMutateCart()
    {
        var cart = new SaleCart(Guid.NewGuid(), list);
        var quote = Quote();
        var line = cart.SetQuote(quote);
        foreach (var invalid in new[] { quote with { Quantity = 0m }, quote with { UnitPrice = -1m }, quote with { PriceListId = Guid.NewGuid() },
            quote with { ProductVersion = 0 }, quote with { RuleId = Guid.Empty }, quote with { ProductId = Guid.Empty },
            quote with { RuleVersion = 0 }, quote with { Name = "" } })
            Assert.ThrowsException<ArgumentException>(() => cart.SetQuote(invalid));
        Assert.ThrowsException<ArgumentException>(() => cart.SetDiscount(line.Id, -1m));
        Assert.ThrowsException<ArgumentException>(() => cart.SetDiscount(line.Id, 26m));
        Assert.ThrowsException<ArgumentException>(() => cart.SetDiscount(line.Id, .001m));
        Assert.ThrowsException<KeyNotFoundException>(() => cart.SetDiscount(Guid.NewGuid(), 1m));
        Assert.AreEqual(25m, cart.Total);
    }

    /// <summary>Verifies: Hold And Resume Preserve Independent Tickets And Do Not Discard Current.</summary>
    [TestMethod]
    public void HoldAndResumePreserveIndependentTicketsAndDoNotDiscardCurrent()
    {
        var workspace = new CartWorkspace(list);
        var first = workspace.Current.Id;
        var original = workspace.Current.SetQuote(Quote(1, 20));
        Assert.AreEqual(first, workspace.Hold());
        Assert.AreNotEqual(first, workspace.Current.Id);
        Assert.AreEqual(0m, workspace.Current.Total);
        workspace.Current.SetQuote(Quote(1, 40));
        Assert.IsFalse(workspace.Resume(first));
        var second = workspace.Hold();
        Assert.IsTrue(workspace.Resume(first));
        Assert.AreEqual(20m, workspace.Current.Total);
        Assert.AreEqual(original.Id, workspace.Current.Lines.Single().Id);
        Assert.AreEqual(first, workspace.Hold());
        Assert.IsTrue(workspace.Resume(second));
        Assert.AreEqual(40m, workspace.Current.Total);
    }

    /// <summary>Verifies: Empty Cart Cannot Be Held And Unknown Cart Cannot Be Resumed.</summary>
    [TestMethod]
    public void EmptyCartCannotBeHeldAndUnknownCartCannotBeResumed()
    {
        var workspace = new CartWorkspace(list);
        Assert.ThrowsException<InvalidOperationException>(() => workspace.Hold());
        Assert.IsFalse(workspace.Resume(Guid.NewGuid()));
        Assert.AreEqual(0, workspace.Held.Count);
    }
}
