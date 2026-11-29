namespace RetailOS.Domain.Catalog;

public enum ProductKind { Stocked = 1, Service = 2 }

public sealed record CatalogProduct(Guid Id, string Sku, string Name, Guid DepartmentId, ProductKind Kind,
    UnitOfMeasure StockUnit, UnitOfMeasure PurchaseUnit, UnitOfMeasure SaleUnit, IReadOnlyList<string> Barcodes)
{
    public static CatalogProduct Create(Guid id, string sku, string name, Guid departmentId, ProductKind kind,
        UnitOfMeasure stockUnit, UnitOfMeasure purchaseUnit, UnitOfMeasure saleUnit, IEnumerable<string> barcodes)
        => throw new NotImplementedException("I07 RED: product validation");

    public decimal SaleToStock(decimal quantity)
        => throw new NotImplementedException("I07 RED: sale conversion");

    public decimal PurchaseToStock(decimal quantity)
        => throw new NotImplementedException("I07 RED: purchase conversion");
}
