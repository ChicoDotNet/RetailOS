using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Pricing;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class MarginPriceTests
{
    /// <summary>Verifies: RF050_RF052_Rounds Up To Half Peso.</summary>
    [TestMethod]
    public void RF050_RF052_RoundsUpToHalfPeso()
        => Assert.AreEqual(108.50m, MarginPrice.Calculate(65m, .40m, .50m));

    /// <summary>Verifies: RF052_Exact Multiple Does Not Increase.</summary>
    [TestMethod]
    public void RF052_ExactMultipleDoesNotIncrease()
        => Assert.AreEqual(100m, MarginPrice.Calculate(80m, .20m, .50m));

    /// <summary>Verifies: RF050_Zero Cost Returns Zero.</summary>
    [TestMethod]
    public void RF050_ZeroCostReturnsZero()
        => Assert.AreEqual(0m, MarginPrice.Calculate(0m, .30m, 1m));

    /// <summary>Verifies: RF050_Rejects Negative Cost.</summary>
    [TestMethod]
    public void RF050_RejectsNegativeCost()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(-1m, .3m, 1m));

    /// <summary>Verifies: RF050_Rejects Invalid Margin.</summary>
    [TestMethod]
    public void RF050_RejectsInvalidMargin()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, 1m, 1m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, -.01m, 1m));
    }

    /// <summary>Verifies: RF052_Rejects Non Positive Increment.</summary>
    [TestMethod]
    public void RF052_RejectsNonPositiveIncrement()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, .3m, 0m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => MarginPrice.Calculate(1m, .3m, -1m));
    }
}
