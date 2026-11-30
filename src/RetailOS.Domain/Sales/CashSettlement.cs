namespace RetailOS.Domain.Sales;

public enum TenderKind { Cash = 1, Card = 2, Transfer = 3 }
/// <summary>External reference records an independently confirmed payment; it does not authorize or capture funds.</summary>
public sealed record Tender(TenderKind Kind, decimal Amount, string? ExternalReference = null);
public sealed record CashSettlement(decimal Total, decimal Tendered, decimal Change, decimal NetCash, decimal NonCash)
{
    /// <summary>Calculates payment coverage and change for the sale total and tenders.</summary>
    public static CashSettlement Calculate(decimal total, IReadOnlyList<Tender> tenders)
    {
        MoneyRules.Validate(total, nameof(total), positive: true);
        ArgumentNullException.ThrowIfNull(tenders);
        if (tenders.Count is < 1 or > 20) throw new ArgumentException("Supply 1–20 tenders.", nameof(tenders));
        decimal cash = 0m, nonCash = 0m;
        var references = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tender in tenders)
        {
            if (tender is null || !Enum.IsDefined(tender.Kind)) throw new ArgumentException("Unsupported tender.");
            MoneyRules.Validate(tender.Amount, nameof(tender.Amount), positive: true);
            if (tender.Kind == TenderKind.Cash)
            {
                if (!string.IsNullOrWhiteSpace(tender.ExternalReference)) throw new ArgumentException("Cash has no external reference.");
                cash = checked(cash + tender.Amount);
            }
            else
            {
                var reference = tender.ExternalReference?.Trim();
                if (string.IsNullOrWhiteSpace(reference) || reference.Length > 100 ||
                    !references.Add(reference)) throw new ArgumentException("An independent unique payment reference is required.");
                nonCash = checked(nonCash + tender.Amount);
            }
        }
        if (nonCash > total || cash < total - nonCash) throw new ArgumentException("Tender amount does not settle the sale.");
        var change = cash - (total - nonCash);
        return new(total, checked(cash + nonCash), change, cash - change, nonCash);
    }
}

public sealed record CashDrawerSummary(decimal OpeningFloat, decimal CashSales, decimal CashRefunds, decimal CashIn, decimal CashOut, decimal Expected, decimal Counted, decimal Difference)
{
    /// <summary>Calculates the expected drawer balance and difference against the counted cash.</summary>
    public static CashDrawerSummary Close(decimal openingFloat, decimal cashSales, decimal cashRefunds,
        decimal cashIn, decimal cashOut, decimal counted)
    {
        MoneyRules.Validate(openingFloat, nameof(openingFloat));
        MoneyRules.Validate(cashSales, nameof(cashSales));
        MoneyRules.Validate(cashRefunds, nameof(cashRefunds));
        MoneyRules.Validate(cashIn, nameof(cashIn));
        MoneyRules.Validate(cashOut, nameof(cashOut));
        MoneyRules.Validate(counted, nameof(counted));
        var expected = checked(openingFloat + cashSales + cashIn - cashRefunds - cashOut);
        if (expected < 0m) throw new ArgumentException("Recorded cash withdrawals exceed available cash.");
        return new(openingFloat, cashSales, cashRefunds, cashIn, cashOut, expected, counted, counted - expected);
    }
}

internal static class MoneyRules
{
    internal static void Validate(decimal amount, string name, bool positive = false)
    {
        if (amount < 0m || (positive && amount == 0m) || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Amount must be nonnegative monetary cents (positive when required).", name);
    }
}
