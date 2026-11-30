using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Plugins;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class IndustryPluginTests
{
    [TestMethod]
    public void RegistryContainsSeventyUniqueFreeIndustries()
    {
        Assert.AreEqual(70, MexicanIndustryCatalog.Modules.Count);
        Assert.AreEqual(70, MexicanIndustryCatalog.Modules.Select(x => x.Id).Distinct().Count());
        Assert.IsTrue(MexicanIndustryCatalog.Modules.All(x => x.IsFree));
    }

    [TestMethod]
    public void FiveIndustriesCombineWithoutDuplicatingSharedProducts()
    {
        var catalog = MexicanIndustryCatalog.SelectProducts(
            ["butchery", "dairy", "grocery", "produce", "stationery", "grocery"]);
        Assert.IsTrue(catalog.Any(x => x.Id == "mx.generic.beef-steak"));
        Assert.IsTrue(catalog.Any(x => x.Id == "mx.generic.lemon"));
        Assert.IsTrue(catalog.Any(x => x.Id == "mx.generic.pencil-hb"));
        Assert.AreEqual(1, catalog.Count(x => x.Id == "mx.generic.milk-1l"));
        Assert.AreEqual(catalog.Count, catalog.Select(x => x.Id).Distinct().Count());
        Assert.IsFalse(catalog.Any(x => x.Id == "mx.generic.wheat-bread"));
    }

    [TestMethod]
    public void UnknownModuleIsRejectedAndEmptySelectionIsValid()
    {
        Assert.ThrowsException<ArgumentException>(() => MexicanIndustryCatalog.SelectProducts(["unknown"]));
        Assert.AreEqual(0, MexicanIndustryCatalog.SelectProducts([]).Count);
    }

    [TestMethod]
    public void SeedProductsDoNotInventCommercialBarcodesOrPrices()
    {
        var catalog = MexicanIndustryCatalog.SelectProducts(["grocery", "butchery"]);
        Assert.IsTrue(catalog.All(x => x.IsGeneric));
        Assert.IsTrue(catalog.All(x => x.Unit is "kg" or "pza"));
    }

    [TestMethod]
    public void RegistryAndSeedResultsCannotBeChangedThroughListInterface()
    {
        var modules = (IList<IndustryModule>)MexicanIndustryCatalog.Modules;
        Assert.ThrowsException<NotSupportedException>(() => modules.Clear());
        var seeds = (IList<MasterProductTemplate>)MexicanIndustryCatalog.SelectProducts(["grocery"]);
        Assert.ThrowsException<NotSupportedException>(() => seeds.Clear());
    }
}
