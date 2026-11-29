using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Catalog;

namespace RetailOS.Application.Tests;

[TestClass]
public sealed class CatalogCsvTests
{
    private const string Header = "sku,nombre,departamento,unidad,codigo,costo,precio";
    [TestMethod]
    public void ReadsExcelCsvWithLeadingZerosQuotedNamesAndDecimals()
    {
        var result = CatalogCsv.Preview("\uFEFF" + Header + "\r\n0001,\"Bistec, corte fino\",Carnicería,kg,0012345,180.50,250.00\r\n");
        Assert.IsTrue(result.IsValid);
        var row = result.Rows.Single();
        Assert.AreEqual("0001", row.Sku);
        Assert.AreEqual("0012345", row.Barcode);
        Assert.AreEqual("Bistec, corte fino", row.Name);
        Assert.AreEqual(180.50m, row.Cost);
        Assert.AreEqual(250m, row.SalePrice);
    }

    [TestMethod]
    public void RejectsBadRowsAndConflictingCodesWithoutSilentlyDroppingErrors()
    {
        var result = CatalogCsv.Preview(Header + "\nA,Uno,Demo,pza,B,1,2\nB,Dos,Demo,pza,C,1,2\nD,Tres,Demo,unknown,E,1,2\nF,Cuatro,Demo,kg,G,-1,2\nH,Cinco,Demo,kg,I,1,\n");
        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(1, result.Rows.Count);
        CollectionAssert.AreEquivalent(new[] { 3, 4, 5, 6 }, result.Issues.Select(x => x.Row).ToArray());
    }

    [TestMethod]
    public void RejectsUnexpectedHeaderEmptyFileAndMalformedQuotes()
    {
        Assert.IsFalse(CatalogCsv.Preview("wrong\n1").IsValid);
        Assert.IsFalse(CatalogCsv.Preview(Header).IsValid);
        Assert.IsFalse(CatalogCsv.Preview("").IsValid);
        Assert.IsFalse(CatalogCsv.Preview(Header + "\nA,\"broken").IsValid);
    }
}
