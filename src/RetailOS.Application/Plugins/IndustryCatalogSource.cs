using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Plugins;

public interface IIndustryCatalogSource
{
    /// <summary>Reads the current trusted templates for a known industry; missing packages may use embedded data.</summary>
    IReadOnlyList<MasterProductTemplate> ReadModule(string id);
}

public sealed class EmbeddedIndustryCatalogSource : IIndustryCatalogSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MasterProductTemplate> ReadModule(string id) => MexicanIndustryCatalog.SelectProducts([id]);
}

public static class IndustryCatalogSnapshot
{
    /// <summary>Resolves a read-only union of trusted module catalogs, rejecting conflicting definitions of shared identifiers.</summary>
    public static IndustrySelection Resolve(IIndustryCatalogSource source, IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(ids);
        var selected = ids.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (selected.Any(id => !MexicanIndustryCatalog.Modules.Any(x => x.Id == id)))
            throw new ArgumentException("Unknown industry.");
        var products = new Dictionary<string, MasterProductTemplate>(StringComparer.Ordinal);
        var departments = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var module in MexicanIndustryCatalog.Modules.Where(x => selected.Contains(x.Id, StringComparer.Ordinal)))
        {
            foreach (var product in source.ReadModule(module.Id))
            {
                if (products.TryGetValue(product.Id, out var previous) && previous != product)
                    throw new InvalidDataException("Conflicting definitions of a shared master template.");
                if (products.TryAdd(product.Id, product)) departments.Add(product.Id, module.Name);
            }
        }
        return new(Array.AsReadOnly(selected), Array.AsReadOnly(products.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray()),
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(departments));
    }
}
