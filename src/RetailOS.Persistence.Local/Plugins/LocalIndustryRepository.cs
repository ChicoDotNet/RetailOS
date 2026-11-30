using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Plugins;
using RetailOS.Contracts.Inventory;
using System.Text.Json;

namespace RetailOS.Persistence.Local.Plugins;

internal sealed class IndustrySelectionRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string ModuleIdsJson { get; set; } = "[]";
}

public sealed class LocalIndustryRepository(LocalStore store) : IIndustryRepository
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> ReadAsync(BranchScope scope, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var row = await db.Set<IndustrySelectionRow>().AsNoTracking().SingleOrDefaultAsync(
            x => x.TenantId == scope.TenantId && x.BranchId == scope.BranchId, ct);
        return Array.AsReadOnly<string>(row is null ? [] : JsonSerializer.Deserialize<string[]>(row.ModuleIdsJson)
            ?? throw new InvalidDataException("Invalid module selection."));
    }

    /// <inheritdoc/>
    public async Task SaveAsync(BranchScope scope, IReadOnlyList<string> ids, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        // Atomic upsert; branch-level settings are deliberately last-write-wins.
        var json = JsonSerializer.Serialize(ids);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO IndustrySelections (TenantId, BranchId, ModuleIdsJson)
            VALUES ({scope.TenantId}, {scope.BranchId}, {json})
            ON CONFLICT (TenantId, BranchId) DO UPDATE SET ModuleIdsJson = excluded.ModuleIdsJson
            """, ct);
    }
}
