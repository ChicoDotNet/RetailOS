using RetailOS.Application.Plugins;
using RetailOS.Domain.Plugins;

namespace RetailOS.Persistence.Local.Plugins;

/// <summary>Uses an authenticated installed module in preference to embedded templates; damaged packages fail closed.</summary>
public sealed class InstalledIndustryCatalogSource(LocalIndustryPackageStore store) : IIndustryCatalogSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MasterProductTemplate> ReadModule(string id) =>
        store.Read(id)?.Products ?? MexicanIndustryCatalog.SelectProducts([id]);
}
