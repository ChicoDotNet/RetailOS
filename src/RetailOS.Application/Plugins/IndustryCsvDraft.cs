using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Plugins;

/// <summary>Creates a draft, not an importable price list until the merchant enters cost and price.</summary>
public static class IndustryCsvDraft
{
    /// <summary>Builds a CSV draft for the selected master templates without inventing cost, price or barcode.</summary>
    public static string Create(IndustrySelection selection, IEnumerable<string> templateIds, bool extended = false)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(templateIds);
        var available = MexicanIndustryCatalog.SelectProducts(selection.ModuleIds).ToDictionary(x => x.Id, StringComparer.Ordinal);
        var selected = templateIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (selected.Length == 0 || selected.Any(x => !available.ContainsKey(x)))
            throw new ArgumentException("Choose available master templates.", nameof(templateIds));
        static string Quote(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";
        var lines = new List<string> { "sku,nombre,departamento,unidad,codigo,costo,precio" + (extended ? ",plantilla,existencia,mayoreo,cantidad_mayoreo" : "") };
        foreach (var id in selected)
        {
            var product = available[id];
            lines.Add(string.Join(",", Quote(product.Id.ToUpperInvariant()), Quote(product.Name),
                Quote(MexicanIndustryCatalog.SuggestedDepartment(id, selection.ModuleIds)), product.Unit, "", "", "") + (extended ? "," + Quote(id) + ",,," : ""));
        }
        return string.Join("\n", lines);
    }
}
