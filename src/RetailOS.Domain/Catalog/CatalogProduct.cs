namespace RetailOS.Domain.Catalog;

public enum ProductKind { Stocked = 1, Service = 2 }

public sealed class CatalogProduct
{
    public Guid Id { get; }
    public string Sku { get; }
    public string Name { get; }
    public Guid DepartmentId { get; }
    public ProductKind Kind { get; }
    public UnitOfMeasure StockUnit { get; }
    public UnitOfMeasure PurchaseUnit { get; }
    public UnitOfMeasure SaleUnit { get; }
    public IReadOnlyList<string> Barcodes { get; }

    private CatalogProduct(Guid id, string sku, string name, Guid departmentId, ProductKind kind,
        UnitOfMeasure stockUnit, UnitOfMeasure purchaseUnit, UnitOfMeasure saleUnit, string[] barcodes)
    {
        Id = id; Sku = sku; Name = name; DepartmentId = departmentId; Kind = kind;
        StockUnit = stockUnit; PurchaseUnit = purchaseUnit; SaleUnit = saleUnit;
        Barcodes = Array.AsReadOnly(barcodes);
    }

    /// <summary>Normalizes an internal SKU or barcode, preserving leading zeros and rejecting unsupported characters.</summary>
    public static string NormalizeCode(string? value)
    {
        var code = value?.Trim() ?? "";
        if (code.Length is < 1 or > 64 || code.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new ArgumentException("Codes must be 1–64 ASCII letters, digits, hyphens, underscores or dots.", nameof(value));
        return code.ToUpperInvariant();
    }

    /// <summary>Creates a validated catalog product with compatible units and normalized codes.</summary>
    public static CatalogProduct Create(Guid id, string sku, string name, Guid departmentId, ProductKind kind,
        UnitOfMeasure stockUnit, UnitOfMeasure purchaseUnit, UnitOfMeasure saleUnit, IEnumerable<string> barcodes)
    {
        if (id == Guid.Empty || departmentId == Guid.Empty || !Enum.IsDefined(kind))
            throw new ArgumentException("Product, department and kind must be valid.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
            throw new ArgumentException("Product name must contain 1–200 characters.", nameof(name));
        ArgumentNullException.ThrowIfNull(stockUnit);
        ArgumentNullException.ThrowIfNull(purchaseUnit);
        ArgumentNullException.ThrowIfNull(saleUnit);
        ArgumentNullException.ThrowIfNull(barcodes);
        if (stockUnit.Dimension != purchaseUnit.Dimension || stockUnit.Dimension != saleUnit.Dimension)
            throw new ArgumentException("All product units must have compatible dimensions.");
        if (kind == ProductKind.Service && (stockUnit.Dimension != QuantityDimension.Piece ||
            stockUnit.FactorToBase != 1m || purchaseUnit.FactorToBase != 1m || saleUnit.FactorToBase != 1m))
            throw new ArgumentException("A service uses a single non-stock-tracked service unit.");
        var codes = barcodes.Select(NormalizeCode).Take(33).ToArray();
        if (codes.Length > 32 || codes.Distinct(StringComparer.Ordinal).Count() != codes.Length)
            throw new ArgumentException("A product supports up to 32 distinct barcodes.", nameof(barcodes));
        return new(id, NormalizeCode(sku), name.Trim(), departmentId, kind, stockUnit, purchaseUnit, saleUnit, codes);
    }

    /// <summary>Converts a quantity in sale units to stock units.</summary>
    public decimal SaleToStock(decimal quantity) => SaleUnit.ConvertTo(quantity, StockUnit);
    /// <summary>Converts a quantity in purchase units to stock units.</summary>
    public decimal PurchaseToStock(decimal quantity) => PurchaseUnit.ConvertTo(quantity, StockUnit);
}
