namespace RetailOS.Domain.Catalog;

public enum QuantityDimension { Piece = 1, Mass = 2, Volume = 3, Length = 4 }

public sealed record UnitOfMeasure(string Symbol, QuantityDimension Dimension, decimal FactorToBase)
{
    public static UnitOfMeasure Create(string symbol, QuantityDimension dimension, decimal factorToBase)
        => throw new NotImplementedException("I07 RED: unit validation");

    public decimal ConvertTo(decimal quantity, UnitOfMeasure target)
        => throw new NotImplementedException("I07 RED: unit conversion");
}
