using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using RetailOS.Domain.Catalog;

namespace RetailOS.Application.Catalog;

public sealed record CsvProductRow(int Row, string Sku, string Name, string Department, string Unit, string? Barcode, decimal Cost, decimal SalePrice, decimal? WholesalePrice = null, decimal? WholesaleMinimumQuantity = null, string? MasterTemplateId = null);
public sealed record CsvIssue(int Row, string Message);
public sealed record CsvPreview(IReadOnlyList<CsvProductRow> Rows, IReadOnlyList<CsvIssue> Issues)
{
    public bool IsValid => Rows.Count > 0 && Issues.Count == 0;
}
public static class CatalogCsv
{
    /// <summary>Parses and validates a CSV draft without writing any products or prices.</summary>
    public static CsvPreview Preview(string text)
    {
        var rows = new List<CsvProductRow>();
        var issues = new List<CsvIssue>();
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2_000_000)
            return new(rows, [new(1, "Archivo vacío o superior al límite de 2 millones de caracteres.")]);
        using var parser = new TextFieldParser(new StringReader(text.TrimStart('\uFEFF')))
        { TextFieldType = FieldType.Delimited, HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = true };
        parser.SetDelimiters(",");
        var codes = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            var header = parser.ReadFields();
            if (header is null || !header.SequenceEqual(new[] { "sku", "nombre", "departamento", "unidad", "codigo", "costo", "precio" }, StringComparer.OrdinalIgnoreCase))
                return new(rows, [new(1, "Encabezados esperados: sku,nombre,departamento,unidad,codigo,costo,precio")]);
            while (!parser.EndOfData)
            {
                var line = checked((int)parser.LineNumber);
                if (rows.Count + issues.Count >= 5000) { issues.Add(new(line, "Máximo 5000 registros por archivo.")); break; }
                var fields = parser.ReadFields();
                if (fields is null || fields.Length != 7) { issues.Add(new(line, "Se requieren siete columnas.")); continue; }
                try
                {
                    var sku = CatalogProduct.NormalizeCode(fields[0]);
                    var barcode = string.IsNullOrWhiteSpace(fields[4]) ? null : CatalogProduct.NormalizeCode(fields[4]);
                    var name = fields[1].Trim();
                    var department = fields[2].Trim();
                    var unit = fields[3].Trim().ToLowerInvariant();
                    if (name.Length is < 1 or > 200 || department.Length is < 1 or > 100 || unit is not ("pza" or "kg" or "l" or "m"))
                        throw new ArgumentException("Nombre, departamento o unidad inválidos (pza, kg, l, m).");
                    const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
                    if (!decimal.TryParse(fields[5], style, CultureInfo.InvariantCulture, out var cost) ||
                        !decimal.TryParse(fields[6], style, CultureInfo.InvariantCulture, out var price) || cost < 0 || price < 0 ||
                        decimal.Round(price, 2) != price)
                        throw new ArgumentException("Costo y precio no negativos con punto decimal; precio de hasta dos decimales.");
                    if (codes.Contains(sku) || (barcode is not null && codes.Contains(barcode)))
                        throw new ArgumentException("SKU o código duplicado dentro del archivo.");
                    codes.Add(sku);
                    if (barcode is not null) codes.Add(barcode);
                    rows.Add(new(line, sku, name, department, unit, barcode, cost, price));
                }
                catch (ArgumentException ex) { issues.Add(new(line, ex.Message)); }
            }
        }
        catch (MalformedLineException) { issues.Add(new(checked((int)Math.Max(1, parser.ErrorLineNumber)), "CSV mal formado; revisa comillas y separadores.")); }
        if (rows.Count == 0 && issues.Count == 0) issues.Add(new(1, "No hay registros."));
        return new(rows.AsReadOnly(), issues.AsReadOnly());
    }
}
