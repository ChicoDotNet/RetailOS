using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using RetailOS.Domain.Catalog;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Catalog;

public sealed record CsvProductRow(int Row, string Sku, string Name, string Department, string Unit, string? Barcode, decimal Cost, decimal SalePrice, decimal? WholesalePrice = null, decimal? WholesaleMinimumQuantity = null, string? MasterTemplateId = null, decimal? OpeningQuantity = null);
public sealed record CsvIssue(int Row, string Message);
public sealed record CsvPreview(IReadOnlyList<CsvProductRow> Rows, IReadOnlyList<CsvIssue> Issues)
{
    public bool IsValid => Rows.Count > 0 && Issues.Count == 0;
}
public static class CatalogCsv
{
    private static decimal? OptionalNumber(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
            throw new ArgumentException("Importe o cantidad inválida; utiliza punto decimal.");
        return value;
    }

    /// <summary>Parses and validates a CSV draft without writing any products or prices.</summary>
    public static CsvPreview Preview(string text, IReadOnlyList<MasterProductTemplate>? trustedTemplates = null)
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
            string[] basic = ["sku", "nombre", "departamento", "unidad", "codigo", "costo", "precio"];
            string[] extended = [..basic, "plantilla", "existencia", "mayoreo", "cantidad_mayoreo"];
            var isExtended = header is not null && header.SequenceEqual(extended, StringComparer.OrdinalIgnoreCase);
            if (!isExtended && (header is null || !header.SequenceEqual(basic, StringComparer.OrdinalIgnoreCase)))
                return new(rows, [new(1, "Encabezados esperados: sku,nombre,departamento,unidad,codigo,costo,precio; opcionalmente añadir plantilla,existencia,mayoreo,cantidad_mayoreo.")]);
            var masterIds = new HashSet<string>(StringComparer.Ordinal);
            var templates = (trustedTemplates ?? MexicanIndustryCatalog.SelectProducts(MexicanIndustryCatalog.Modules.Select(x => x.Id))).ToDictionary(x => x.Id, StringComparer.Ordinal);
            while (!parser.EndOfData)
            {
                var line = checked((int)parser.LineNumber);
                if (rows.Count + issues.Count >= 5000) { issues.Add(new(line, "Máximo 5000 registros por archivo.")); break; }
                var fields = parser.ReadFields();
                if (fields is null || fields.Length != (isExtended ? 11 : 7)) { issues.Add(new(line, "Número de columnas incompatible con el encabezado.")); continue; }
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
                    string? master = null;
                    decimal? opening = null, bulk = null, minimum = null;
                    if (isExtended)
                    {
                        master = string.IsNullOrWhiteSpace(fields[7]) ? null : fields[7].Trim();
                        if (master is not null && (!templates.TryGetValue(master, out var template) || template.Unit != unit || masterIds.Contains(master)))
                            throw new ArgumentException("Plantilla desconocida, duplicada o unidad incompatible.");
                        opening = OptionalNumber(fields[8]);
                        bulk = OptionalNumber(fields[9]);
                        minimum = OptionalNumber(fields[10]);
                        if (opening is < 0m || (unit == "pza" && opening is decimal pieces && decimal.Truncate(pieces) != pieces))
                            throw new ArgumentException("Existencia inicial inválida; las piezas deben ser enteras.");
                        if (bulk.HasValue != minimum.HasValue || (bulk is decimal b && (b <= 0 || b > price || decimal.Round(b, 2) != b)) ||
                            (minimum is decimal q && (q <= 0 || (unit == "pza" && decimal.Truncate(q) != q))))
                            throw new ArgumentException("Mayoreo requiere precio positivo no superior al menudeo y cantidad mínima válida.");
                    }
                    if (codes.Contains(sku) || (barcode is not null && codes.Contains(barcode)))
                        throw new ArgumentException("SKU o código duplicado dentro del archivo.");
                    codes.Add(sku);
                    if (barcode is not null) codes.Add(barcode);
                    if (master is not null) masterIds.Add(master);
                    rows.Add(new(line, sku, name, department, unit, barcode, cost, price, bulk, minimum, master, opening));
                }
                catch (ArgumentException ex) { issues.Add(new(line, ex.Message)); }
            }
        }
        catch (MalformedLineException) { issues.Add(new(checked((int)Math.Max(1, parser.ErrorLineNumber)), "CSV mal formado; revisa comillas y separadores.")); }
        if (rows.Count == 0 && issues.Count == 0) issues.Add(new(1, "No hay registros."));
        return new(rows.AsReadOnly(), issues.AsReadOnly());
    }
}
