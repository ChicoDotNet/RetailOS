using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

public sealed record CsvProductRow(int Row, string Sku, string Name, string Department, string Unit, string? Barcode, decimal Cost, decimal SalePrice);
public sealed record CsvIssue(int Row, string Message);
public sealed record CsvPreview(IReadOnlyList<CsvProductRow> Rows, IReadOnlyList<CsvIssue> Issues)
{
    public bool IsValid => Rows.Count > 0 && Issues.Count == 0;
}
public static class CatalogCsv
{
    public static CsvPreview Preview(string text) => throw new NotImplementedException("I08 RED");
}
