using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Pricing;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class MarginPriceTests
{
    [TestMethod]
    public void RF050_RF052_RoundsUpToHalfPeso()
        => Assert.AreEqual(108.50m, MarginPrice.Calculate(65m, .40m, .50m));

    [TestMethod]
    public void RF052_ExactMultipleDoesNotIncrease()
        => Assert.AreEqual(100m, MarginPrice.Calculate(80m, .20m, .50m));

    [TestMethod]
    public void RF050_ZeroCostReturnsZero()
        => Assert.AreEqual(0m, MarginPrice.Calculate(0m, .30m, 1m));

    [TestMethod]
    public void RF050_RejectsNegativeCost()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(-1m, .3m, 1m));

    [TestMethod]
    public void RF050_RejectsInvalidMargin()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, 1m, 1m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, -.01m, 1m));
    }

    [TestMethod]
    public void RF052_RejectsNonPositiveIncrement()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, .3m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, .3m, -1m));
    }
}
