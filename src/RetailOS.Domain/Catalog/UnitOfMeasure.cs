namespace RetailOS.Domain.Catalog;

public enum QuantityDimension { Piece = 1, Mass = 2, Volume = 3, Length = 4 }

/// <summary>Factor expressed in the canonical unit (piece, kg, litre or metre).</summary>
public sealed record UnitOfMeasure
{
    public string Symbol { get; }
    public QuantityDimension Dimension { get; }
    public decimal FactorToBase { get; }

    private UnitOfMeasure(string symbol, QuantityDimension dimension, decimal factor)
        => (Symbol, Dimension, FactorToBase) = (symbol, dimension, factor);

    /// <summary>Creates a unit with a positive conversion factor in the specified dimension.</summary>
    public static UnitOfMeasure Create(string symbol, QuantityDimension dimension, decimal factorToBase)
    {
        if (string.IsNullOrWhiteSpace(symbol) || symbol.Trim().Length > 20 || !Enum.IsDefined(dimension))
            throw new ArgumentException("Invalid unit symbol or dimension.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(factorToBase);
        if (dimension == QuantityDimension.Piece && decimal.Truncate(factorToBase) != factorToBase)
            throw new ArgumentException("A piece package must represent a whole number of pieces.");
        return new(symbol.Trim(), dimension, factorToBase);
    }

    /// <summary>Converts quantities between units of the same dimension.</summary>
    public decimal ConvertTo(decimal quantity, UnitOfMeasure target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        if (Dimension != target.Dimension) throw new ArgumentException("Incompatible unit dimensions.", nameof(target));
        var baseQuantity = quantity * FactorToBase;
        if (Dimension == QuantityDimension.Piece && decimal.Truncate(baseQuantity) != baseQuantity)
            throw new ArgumentException("Fractional individual pieces are not allowed.", nameof(quantity));
        return baseQuantity / target.FactorToBase;
    }
}
