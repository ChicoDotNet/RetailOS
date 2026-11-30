using RetailOS.Application.Catalog;
using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Branch;

/// <summary>Serializable unit representation for the internal branch-service contract.</summary>
public sealed record BranchUnitDto(string Symbol, QuantityDimension Dimension, decimal FactorToBase);

/// <summary>Serializable product representation that keeps the HTTP contract independent from domain constructors.</summary>
public sealed record BranchProductDto(Guid Id, string Sku, string Name, Guid DepartmentId, ProductKind Kind,
    BranchUnitDto StockUnit, BranchUnitDto PurchaseUnit, BranchUnitDto SaleUnit, string[] Barcodes,
    int Version, bool Active, string? MasterTemplateId)
{
    /// <summary>Creates a transport DTO from a validated catalog entry.</summary>
    public static BranchProductDto FromEntry(ProductEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var p = entry.Product;
        return new(p.Id, p.Sku, p.Name, p.DepartmentId, p.Kind,
            Unit(p.StockUnit), Unit(p.PurchaseUnit), Unit(p.SaleUnit), p.Barcodes.ToArray(),
            entry.Version, entry.Active, entry.MasterTemplateId);
    }

    /// <summary>Reconstructs a validated catalog entry from branch-service data, rejecting malformed units or product fields.</summary>
    public ProductEntry ToEntry() => new(
        CatalogProduct.Create(Id, Sku, Name, DepartmentId, Kind,
            FromUnit(StockUnit), FromUnit(PurchaseUnit), FromUnit(SaleUnit), Barcodes ?? []),
        Version, Active, MasterTemplateId);

    private static BranchUnitDto Unit(UnitOfMeasure unit) => new(unit.Symbol, unit.Dimension, unit.FactorToBase);
    private static UnitOfMeasure FromUnit(BranchUnitDto unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return UnitOfMeasure.Create(unit.Symbol, unit.Dimension, unit.FactorToBase);
    }
}
