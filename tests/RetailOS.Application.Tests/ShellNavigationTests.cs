using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Shell;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class ShellNavigationTests
{
    /// <summary>Verifies: Shell Starts At Home.</summary>
    [TestMethod]
    public void ShellStartsAtHome()
        => Assert.AreEqual(ShellPage.Home, new ShellNavigation().Current);

    /// <summary>Verifies: Routes Activate Only Available Pages.</summary>
    [TestMethod]
    public void RoutesActivateOnlyAvailablePages()
    {
        var navigation = new ShellNavigation();
        Assert.IsTrue(navigation.TryNavigate("pricing"));
        Assert.AreEqual(ShellPage.Pricing, navigation.Current);
        Assert.IsTrue(navigation.TryNavigate("settings"));
        Assert.AreEqual(ShellPage.Settings, navigation.Current);
        Assert.IsTrue(navigation.TryNavigate("catalog"));
        Assert.AreEqual(ShellPage.Catalog, navigation.Current);
        Assert.IsTrue(navigation.TryNavigate("home"));
        Assert.AreEqual(ShellPage.Home, navigation.Current);
    }

    /// <summary>Verifies: Invalid Routes Preserve Current Page.</summary>
    [TestMethod]
    public void InvalidRoutesPreserveCurrentPage()
    {
        var navigation = new ShellNavigation();
        navigation.TryNavigate("pricing");
        foreach (var route in new string?[] { null, "", "sales", "Pricing" })
        {
            Assert.IsFalse(navigation.TryNavigate(route));
            Assert.AreEqual(ShellPage.Pricing, navigation.Current);
        }
    }
}
