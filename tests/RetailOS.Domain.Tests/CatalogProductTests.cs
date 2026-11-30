using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Catalog;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class CatalogProductTests
{
    private static UnitOfMeasure Piece => UnitOfMeasure.Create("pza", QuantityDimension.Piece, 1m);
    private static UnitOfMeasure Kilo => UnitOfMeasure.Create("kg", QuantityDimension.Mass, 1m);
    private static UnitOfMeasure Gram => UnitOfMeasure.Create("g", QuantityDimension.Mass, .001m);
    private static CatalogProduct Make(string sku = " 001-ab ", IEnumerable<string>? codes = null,
        UnitOfMeasure? stock = null, UnitOfMeasure? purchase = null, UnitOfMeasure? sale = null,
        ProductKind kind = ProductKind.Stocked) =>
        CatalogProduct.Create(Guid.NewGuid(), sku, "  Bistec de res  ", Guid.NewGuid(), kind,
            stock ?? Kilo, purchase ?? Kilo, sale ?? Gram, codes ?? new[] { "0012345678905", "0001" });

    /// <summary>Verifies: Preserves Leading Zeroes And Normalizes Sku And Names.</summary>
    [TestMethod]
    public void PreservesLeadingZeroesAndNormalizesSkuAndNames()
    {
        var p = Make();
        Assert.AreEqual("001-AB", p.Sku);
        Assert.AreEqual("Bistec de res", p.Name);
        Assert.AreEqual("0012345678905", p.Barcodes[0]);
        Assert.AreEqual("0001", p.Barcodes[1]);
    }

    /// <summary>Verifies: Converts Grams To Kilograms Exactly And Packages To Stock Pieces.</summary>
    [TestMethod]
    public void ConvertsGramsToKilogramsExactlyAndPackagesToStockPieces()
    {
        Assert.AreEqual(.750m, Make().SaleToStock(750m));
        Assert.AreEqual(750m, Kilo.ConvertTo(.750m, Gram));
        var box = UnitOfMeasure.Create("caja", QuantityDimension.Piece, 12m);
        var p = Make(stock: Piece, purchase: box, sale: Piece);
        Assert.AreEqual(24m, p.PurchaseToStock(2m));
        Assert.AreEqual(3m, p.SaleToStock(3m));
    }

    /// <summary>Verifies: Supports Volume And Length But Rejects Cross Dimension.</summary>
    [TestMethod]
    public void SupportsVolumeAndLengthButRejectsCrossDimension()
    {
        var ml = UnitOfMeasure.Create("ml", QuantityDimension.Volume, .001m);
        var litre = UnitOfMeasure.Create("l", QuantityDimension.Volume, 1m);
        var cm = UnitOfMeasure.Create("cm", QuantityDimension.Length, .01m);
        var metre = UnitOfMeasure.Create("m", QuantityDimension.Length, 1m);
        Assert.AreEqual(1.5m, ml.ConvertTo(1500, litre));
        Assert.AreEqual(.25m, cm.ConvertTo(25, metre));
        Assert.ThrowsException<ArgumentException>(() => Make(sale: Piece));
        Assert.ThrowsException<ArgumentException>(() => ml.ConvertTo(1m, metre));
    }

    /// <summary>Verifies: Rejects Invalid Units Quantities And Product Identifiers.</summary>
    [TestMethod]
    public void RejectsInvalidUnitsQuantitiesAndProductIdentifiers()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => UnitOfMeasure.Create("kg", QuantityDimension.Mass, 0m));
        Assert.ThrowsException<ArgumentException>(() => UnitOfMeasure.Create("half", QuantityDimension.Piece, .5m));
        Assert.ThrowsException<ArgumentException>(() => UnitOfMeasure.Create("", QuantityDimension.Mass, 1m));
        Assert.ThrowsException<ArgumentException>(() => UnitOfMeasure.Create("x", (QuantityDimension)99, 1m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => Kilo.ConvertTo(-1m, Gram));
        Assert.ThrowsException<ArgumentException>(() => Piece.ConvertTo(.5m, Piece));
        Assert.ThrowsException<ArgumentException>(() => Make(sku: " "));
        Assert.ThrowsException<ArgumentException>(() => Make(sku: "ABC DEF"));
        Assert.ThrowsException<ArgumentException>(() => Make(kind: (ProductKind)99));
        Assert.ThrowsException<ArgumentException>(() => CatalogProduct.Create(Guid.Empty, "A", "X", Guid.NewGuid(), ProductKind.Stocked, Piece, Piece, Piece, []));
        Assert.ThrowsException<ArgumentException>(() => CatalogProduct.Create(Guid.NewGuid(), "A", "X", Guid.Empty, ProductKind.Stocked, Piece, Piece, Piece, []));
    }

    /// <summary>Verifies: Rejects Duplicate Or Malformed Barcodes And Copies Input.</summary>
    [TestMethod]
    public void RejectsDuplicateOrMalformedBarcodesAndCopiesInput()
    {
        Assert.ThrowsException<ArgumentException>(() => Make(codes: new[] { "abc", "ABC" }));
        Assert.ThrowsException<ArgumentException>(() => Make(codes: new[] { "123 456" }));
        var source = new[] { "00001" };
        var product = Make(codes: source);
        source[0] = "changed";
        Assert.AreEqual("00001", product.Barcodes[0]);
    }

    /// <summary>Verifies: Services May Have No Barcode But Require Piece Unit.</summary>
    [TestMethod]
    public void ServicesMayHaveNoBarcodeButRequirePieceUnit()
    {
        var p = Make(codes: [], stock: Piece, purchase: Piece, sale: Piece, kind: ProductKind.Service);
        Assert.AreEqual(ProductKind.Service, p.Kind);
        Assert.AreEqual(0, p.Barcodes.Count);
        Assert.ThrowsException<ArgumentException>(() => Make(kind: ProductKind.Service));
    }
}
