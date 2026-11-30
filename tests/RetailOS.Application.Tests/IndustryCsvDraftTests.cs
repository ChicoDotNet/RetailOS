using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;
using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class IndustryCsvDraftTests
{
    /// <summary>Verifies: Draft Deduplicates And Requires Real Costs And Prices.</summary>
    [TestMethod]
    public void DraftDeduplicatesAndRequiresRealCostsAndPrices()
    {
        string[] ids = ["dairy", "grocery"];
        var state = new IndustrySelection(ids, MexicanIndustryCatalog.SelectProducts(ids));
        var csv = IndustryCsvDraft.Create(state, ["mx.generic.milk-1l", "mx.generic.milk-1l"]);
        Assert.AreEqual(2, csv.Split('\n').Length);
        Assert.IsFalse(CatalogCsv.Preview(csv).IsValid);
        // Replace the two empty numeric fields, preserving empty barcode.
        var preview = CatalogCsv.Preview(csv.TrimEnd(',') + ",,15,25");
        Assert.IsTrue(preview.IsValid);
        Assert.AreEqual("MX.GENERIC.MILK-1L", preview.Rows.Single().Sku);
        Assert.IsNull(preview.Rows.Single().Barcode);
        Assert.AreEqual(15m, preview.Rows.Single().Cost);
    }

    /// <summary>Verifies: Unselected Templates Are Rejected.</summary>
    [TestMethod]
    public void UnselectedTemplatesAreRejected()
    {
        var state = new IndustrySelection(["dairy"], MexicanIndustryCatalog.SelectProducts(["dairy"]));
        Assert.ThrowsException<ArgumentException>(() => IndustryCsvDraft.Create(state, ["mx.generic.lemon"]));
        Assert.ThrowsException<ArgumentException>(() => IndustryCsvDraft.Create(state, []));
    }
}
