using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Plugins;

namespace RetailOS.Application.Plugins;

public sealed record IndustrySelection(IReadOnlyList<string> ModuleIds, IReadOnlyList<MasterProductTemplate> Products, IReadOnlyDictionary<string, string>? Departments = null)
{
    /// <summary>Returns the department suggested by the resolved source, including newly installed templates.</summary>
    public string DepartmentFor(string templateId) => Departments is not null
        ? Departments[templateId] : MexicanIndustryCatalog.SuggestedDepartment(templateId, ModuleIds);
}

public interface IIndustryRepository
{
    /// <summary>Reads the selected module identifiers for the supplied branch scope.</summary>
    Task<IReadOnlyList<string>> ReadAsync(BranchScope scope, CancellationToken ct = default);
    /// <summary>Persists the selected industry identifiers without modifying commercial inventory.</summary>
    Task SaveAsync(BranchScope scope, IReadOnlyList<string> ids, CancellationToken ct = default);
}

public sealed class IndustryService(ILocalIdentity identity, IIndustryRepository repository, IIndustryCatalogSource? source = null)
{
    /// <summary>Reads the current branch's selected industries and available templates.</summary>
    public async Task<CatalogResult<IndustrySelection>> ReadAsync(string token, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ReadCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, null);
        var ids = await repository.ReadAsync(session.Installation.Scope, ct);
        return new(CatalogStatus.Success, IndustryCatalogSnapshot.Resolve(source ?? new EmbeddedIndustryCatalogSource(), ids));
    }

    /// <summary>Persists the selected industry identifiers without modifying commercial inventory.</summary>
    public async Task<CatalogResult<IndustrySelection>> SaveAsync(string token, IEnumerable<string> ids, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManageCatalog, ct);
        if (session is null) return new(CatalogStatus.Denied, null);
        if (ids is null) return new(CatalogStatus.Invalid, null);
        var selected = Array.AsReadOnly(ids.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        IndustrySelection selection;
        try { selection = IndustryCatalogSnapshot.Resolve(source ?? new EmbeddedIndustryCatalogSource(), selected); }
        catch (ArgumentException) { return new(CatalogStatus.Invalid, null); }
        await repository.SaveAsync(session.Installation.Scope, selected, ct);
        return new(CatalogStatus.Success, selection);
    }
}
