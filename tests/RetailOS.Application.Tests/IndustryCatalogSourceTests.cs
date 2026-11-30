using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Plugins;
using RetailOS.Application.Catalog;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class IndustryCatalogSourceTests
{
    private sealed class Source : IIndustryCatalogSource
    {
        /// <summary>Returns a synthetic installed catalog for one module, otherwise embedded data.</summary>
        public IReadOnlyList<MasterProductTemplate> ReadModule(string id) => id == "butchery"
            ? [new("mx.generic.synthetic-cut", "Corte sintético", "kg")]
            : MexicanIndustryCatalog.SelectProducts([id]);
    }

    /// <summary>Ensures selection, department, CSV draft and validation use the same package snapshot.</summary>
    [TestMethod]
    public void InstalledTemplateFlowsThroughCsv()
    {
        var selection = IndustryCatalogSnapshot.Resolve(new Source(), ["butchery"]);
        Assert.AreEqual("Carnicería", selection.DepartmentFor("mx.generic.synthetic-cut"));
        Assert.AreEqual(1, selection.Products.Count);
        var draft = IndustryCsvDraft.Create(selection, ["mx.generic.synthetic-cut"], true);
        StringAssert.Contains(draft, "mx.generic.synthetic-cut");
        var csv = "sku,nombre,departamento,unidad,codigo,costo,precio,plantilla,existencia,mayoreo,cantidad_mayoreo\n" +
            "SYN,Corte sintético,Carnicería,kg,,10,20,mx.generic.synthetic-cut,2,,";
        Assert.IsFalse(CatalogCsv.Preview(csv).IsValid);
        Assert.IsTrue(CatalogCsv.Preview(csv, selection.Products).IsValid);
    }

    /// <summary>Preserves shared product identity and rejects inconsistent definitions.</summary>
    [TestMethod]
    public void SharedProductsAreDeduplicatedAndConflictsRejected()
    {
        var selected = IndustryCatalogSnapshot.Resolve(new EmbeddedIndustryCatalogSource(), ["dairy", "grocery"]);
        Assert.AreEqual(1, selected.Products.Count(x => x.Id == "mx.generic.milk-1l"));
        Assert.ThrowsException<InvalidDataException>(() => IndustryCatalogSnapshot.Resolve(new ConflictSource(), ["dairy", "grocery"]));
    }

    private sealed class ConflictSource : IIndustryCatalogSource
    {
        /// <summary>Returns incompatible definitions of a shared synthetic product.</summary>
        public IReadOnlyList<MasterProductTemplate> ReadModule(string id) =>
            [new("mx.generic.conflict", "Conflicto", id == "dairy" ? "kg" : "pza")];
    }
}
