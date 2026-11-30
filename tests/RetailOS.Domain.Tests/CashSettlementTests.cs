using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Sales;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class CashSettlementTests
{
    /// <summary>Verifies: Cash Change And Mixed Tenders Balance To The Cent.</summary>
    [TestMethod]
    public void CashChangeAndMixedTendersBalanceToTheCent()
    {
        var cash = CashSettlement.Calculate(175.50m, [new(TenderKind.Cash, 200)]);
        Assert.AreEqual(24.50m, cash.Change);
        Assert.AreEqual(175.50m, cash.NetCash);
        var mixed = CashSettlement.Calculate(175.50m, [new(TenderKind.Card, 100, "approved-001"), new(TenderKind.Cash, 100)]);
        Assert.AreEqual(24.50m, mixed.Change);
        Assert.AreEqual(75.50m, mixed.NetCash);
        Assert.AreEqual(100m, mixed.NonCash);
        Assert.AreEqual(mixed.Total, mixed.NetCash + mixed.NonCash);
        Assert.AreEqual(200m, mixed.Tendered);
    }

    /// <summary>Verifies: Electronic Tenders Require References And Cannot Generate Cash Change.</summary>
    [TestMethod]
    public void ElectronicTendersRequireReferencesAndCannotGenerateCashChange()
    {
        var card = CashSettlement.Calculate(50, [new(TenderKind.Card, 50, "A")]);
        Assert.AreEqual(0m, card.Change);
        Assert.AreEqual(0m, card.NetCash);
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Card, 51, "A")]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Transfer, 60, "T"), new(TenderKind.Cash, 10)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Card, 50)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Card, 25, "A"), new(TenderKind.Card, 25, "A")]));
    }

    /// <summary>Verifies: Underpayment Invalid Money And Unsupported Tender Fail Closed.</summary>
    [TestMethod]
    public void UnderpaymentInvalidMoneyAndUnsupportedTenderFailClosed()
    {
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Cash, 49.99m)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50.001m, [new(TenderKind.Cash, 60)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Cash, -1), new(TenderKind.Cash, 51)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new((TenderKind)99, 50)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(0, []));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Cash, 50.001m)]));
        Assert.ThrowsException<ArgumentException>(() => CashSettlement.Calculate(50, [new(TenderKind.Cash, 50, "not-applicable")]));
    }

    /// <summary>Verifies: Drawer Closing Separates Cash From Electronic Sales And Shows Discrepancy.</summary>
    [TestMethod]
    public void DrawerClosingSeparatesCashFromElectronicSalesAndShowsDiscrepancy()
    {
        var cut = CashDrawerSummary.Close(500m, 175.50m, 25m, 50m, 100m, 600m);
        Assert.AreEqual(600.50m, cut.Expected);
        Assert.AreEqual(-.50m, cut.Difference);
        var exact = CashDrawerSummary.Close(500, 0, 0, 0, 0, 500);
        Assert.AreEqual(0m, exact.Difference);
        Assert.ThrowsException<ArgumentException>(() => CashDrawerSummary.Close(100, 0, 0, 0, 101, 0));
        Assert.ThrowsException<ArgumentException>(() => CashDrawerSummary.Close(100, 0, 0, 0, 0, -1));
        Assert.ThrowsException<ArgumentException>(() => CashDrawerSummary.Close(100, 0, 0, 0, 0, 99.999m));
    }
}
