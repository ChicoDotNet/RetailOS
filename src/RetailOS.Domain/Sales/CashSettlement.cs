namespace RetailOS.Domain.Sales;

public enum TenderKind { Cash = 1, Card = 2, Transfer = 3 }
public sealed record Tender(TenderKind Kind, decimal Amount, string? ExternalReference = null);
public sealed record CashSettlement(decimal Total, decimal Tendered, decimal Change, decimal NetCash, decimal NonCash)
{
    public static CashSettlement Calculate(decimal total, IReadOnlyList<Tender> tenders)
        => throw new NotImplementedException("I12 RED");
}

public sealed record CashDrawerSummary(decimal OpeningFloat, decimal CashSales, decimal CashRefunds, decimal CashIn, decimal CashOut, decimal Expected, decimal Counted, decimal Difference)
{
    public static CashDrawerSummary Close(decimal openingFloat, decimal cashSales, decimal cashRefunds,
        decimal cashIn, decimal cashOut, decimal counted) => throw new NotImplementedException("I12 RED");
}
