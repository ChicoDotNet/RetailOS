using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Plugins;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class IndustryPluginTests
{
    /// <summary>Verifies: Registry Contains Seventy Unique Free Industries.</summary>
    [TestMethod]
    public void RegistryContainsSeventyUniqueFreeIndustries()
    {
        Assert.AreEqual(70, MexicanIndustryCatalog.Modules.Count);
        Assert.AreEqual(70, MexicanIndustryCatalog.Modules.Select(x => x.Id).Distinct().Count());
        Assert.IsTrue(MexicanIndustryCatalog.Modules.All(x => x.IsFree));
    }

    /// <summary>Verifies: Five Industries Combine Without Duplicating Shared Products.</summary>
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

    /// <summary>Verifies: Unknown Module Is Rejected And Empty Selection Is Valid.</summary>
    [TestMethod]
    public void UnknownModuleIsRejectedAndEmptySelectionIsValid()
    {
        Assert.ThrowsException<ArgumentException>(() => MexicanIndustryCatalog.SelectProducts(["unknown"]));
        Assert.AreEqual(0, MexicanIndustryCatalog.SelectProducts([]).Count);
    }

    /// <summary>Verifies: Seed Products Do Not Invent Commercial Barcodes Or Prices.</summary>
    [TestMethod]
    public void SeedProductsDoNotInventCommercialBarcodesOrPrices()
    {
        var catalog = MexicanIndustryCatalog.SelectProducts(["grocery", "butchery"]);
        Assert.IsTrue(catalog.All(x => x.IsGeneric));
        Assert.IsTrue(catalog.All(x => x.Unit is "kg" or "pza"));
    }

    /// <summary>Verifies: Registry And Seed Results Cannot Be Changed Through List Interface.</summary>
    [TestMethod]
    public void RegistryAndSeedResultsCannotBeChangedThroughListInterface()
    {
        var modules = (IList<IndustryModule>)MexicanIndustryCatalog.Modules;
        Assert.ThrowsException<NotSupportedException>(() => modules.Clear());
        var seeds = (IList<MasterProductTemplate>)MexicanIndustryCatalog.SelectProducts(["grocery"]);
        Assert.ThrowsException<NotSupportedException>(() => seeds.Clear());
    }
    /// <summary>Verifies that the priority industries provide a broad generic assortment with unique stable identifiers.</summary>
    [TestMethod]
    public void PriorityIndustriesProvideExpandedUniqueTemplates()
    {
        var catalog = MexicanIndustryCatalog.SelectProducts(["butchery", "dairy", "grocery", "produce", "stationery"]);
        Assert.AreEqual(201, catalog.Count);
        Assert.AreEqual(catalog.Count, catalog.Select(x => x.Id).Distinct().Count());
        Assert.IsTrue(catalog.All(x => x.Id.StartsWith("mx.generic.", StringComparison.Ordinal) && x.Id.Length <= 64));
        Assert.IsTrue(catalog.All(x => x.Unit is "kg" or "pza"));
    }
}
