using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Pricing;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class PriceQuotePresenterTests
{
    [TestMethod]
    public void CalculatesKnownPriceAndRejectsInvalidInput()
    {
        var view = new FakeView();
        using var presenter = new PriceQuotePresenter(view);
        view.Click();
        Assert.IsTrue(view.Success);
        StringAssert.Contains(view.Message, "108.50");
        view.CostText = "invalid";
        view.Click();
        Assert.IsFalse(view.Success);
        view.CostText = "65";
        view.MarginText = "100";
        view.Click();
        Assert.IsFalse(view.Success);
    }

    [TestMethod]
    public void DisposingUnsubscribesFromView()
    {
        var view = new FakeView();
        var presenter = new PriceQuotePresenter(view);
        presenter.Dispose();
        view.Click();
        Assert.AreEqual(0, view.ResultCount);
    }

    private sealed class FakeView : IPriceQuoteView
    {
        public event EventHandler? CalculateRequested;
        public string CostText { get; set; } = "65";
        public string MarginText { get; set; } = "40";
        public decimal Increment => .5m;
        public string Message { get; private set; } = "";
        public bool Success { get; private set; }
        public int ResultCount { get; private set; }
        public void ShowResult(string message, bool success) { Message = message; Success = success; ResultCount++; }
        public void Click() => CalculateRequested?.Invoke(this, EventArgs.Empty);
    }
}
