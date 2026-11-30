using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetailOS.Application.Catalog;
using RetailOS.Application.Pricing;
using RetailOS.Domain.Pricing;

namespace RetailOS.Persistence.Local.Pricing;

public sealed class LocalPriceBook(LocalStore store) : IPriceBookRepository
{
    /// <inheritdoc/>
    public async Task<PriceBookResult<PriceListInfo>> CreateListAsync(CatalogActor actor, string name, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        var row = new PriceListRow { TenantId = actor.TenantId, Id = Guid.NewGuid(), Name = name, NormalizedName = name.Trim().ToUpperInvariant() };
        db.PriceLists.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 })
        { return new(PriceBookStatus.Duplicate, null); }
        return new(PriceBookStatus.Success, new(row.Id, row.Name));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PriceListInfo>> ListsAsync(Guid tenantId, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        return await db.PriceLists.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.NormalizedName)
            .Select(x => new PriceListInfo(x.Id, x.Name)).ToListAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<PriceBookResult<StoredPrice>> AddRuleAsync(CatalogActor actor, Guid branchId, PriceDraft draft, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var tenant = actor.TenantId;
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == draft.ProductId && x.Active, ct);
        if (product is null || !await db.PriceLists.AnyAsync(x => x.TenantId == tenant && x.Id == draft.ListId, ct))
            return new(PriceBookStatus.NotFound, null);
        if (product.Version != draft.ProductVersion) return new(PriceBookStatus.StaleProduct, null);
        try { _ = PriceQuoteCalculator.Calculate(draft.CostPerStockUnit, product.SaleFactor / product.StockFactor, draft.Method, draft.Value, draft.Increment, draft.MinimumMargin); }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return new(PriceBookStatus.Invalid, null); }

        Guid? branch = draft.BranchOnly ? branchId : null;
        var start = draft.ValidFrom.ToUniversalTime();
        var previous = await db.PriceRules.AsNoTracking().Where(x => x.TenantId == tenant && x.ProductId == draft.ProductId &&
            x.ListId == draft.ListId && x.BranchId == branch).ToListAsync(ct);
        var version = checked(previous.Where(x => x.MinimumQuantity == draft.MinimumQuantity && x.ValidFrom == start)
            .Select(x => x.Version).DefaultIfEmpty(0).Max() + 1);
        var row = new PriceRuleRow
        {
            TenantId = tenant, Id = Guid.NewGuid(), ProductId = product.Id, ProductVersion = product.Version,
            ListId = draft.ListId, BranchId = branch, Version = version, Cost = draft.CostPerStockUnit,
            Method = (int)draft.Method, Value = draft.Value, Increment = draft.Increment, MinimumMargin = draft.MinimumMargin,
            MinimumQuantity = draft.MinimumQuantity, ValidFrom = start, ValidUntil = draft.ValidUntil?.ToUniversalTime(),
            ActorId = actor.UserId, CreatedAt = DateTimeOffset.UtcNow
        };
        db.PriceRules.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(PriceBookStatus.Success, new(row.ProductId, row.ProductVersion, row.Cost, Rule(row)));
    }

    /// <inheritdoc/>
    public async Task<PriceBookResult<SalePrice>> QuoteAsync(Guid tenantId, Guid branchId, Guid productId, Guid listId, decimal quantity, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var db = store.CreateContext();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await QuoteInContextAsync(db, tenantId, branchId, productId, listId, quantity, now, ct);
    }

    internal static async Task<PriceBookResult<SalePrice>> QuoteInContextAsync(LocalDbContext db, Guid tenantId, Guid branchId,
        Guid productId, Guid listId, decimal quantity, DateTimeOffset now, CancellationToken ct)
    {
        var product = await db.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == productId && x.Active, ct);
        if (product is null) return new(PriceBookStatus.NotFound, null);
        var all = await db.PriceRules.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProductId == productId &&
            x.ListId == listId && (x.BranchId == null || x.BranchId == branchId)).ToListAsync(ct);
        // A revision replaces the prior version of that effective rule, including its end date.
        var current = all.GroupBy(x => (x.BranchId, x.MinimumQuantity, x.ValidFrom))
            .SelectMany(g => g.Where(x => x.Version == g.Max(y => y.Version))).ToArray();
        var result = PriceRuleResolver.Resolve(current.Select(Rule), listId, branchId, quantity, now);
        if (result.Status != PriceResolutionStatus.Found)
            return new(result.Status == PriceResolutionStatus.Ambiguous ? PriceBookStatus.Ambiguous : PriceBookStatus.NotFound, null);
        var selected = current.Single(x => x.Id == result.Rule!.Id);
        if (selected.ProductVersion != product.Version) return new(PriceBookStatus.StaleProduct, null);
        try
        {
            var quote = PriceQuoteCalculator.Calculate(selected.Cost, product.SaleFactor / product.StockFactor,
                (PriceMethod)selected.Method, selected.Value, selected.Increment, selected.MinimumMargin);
            return new(PriceBookStatus.Success, new(productId, product.Version, selected.Id, selected.Version, quote.NetPrice, quote.RequiresApproval));
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        { return new(PriceBookStatus.Invalid, null); }
    }

    private static PriceRule Rule(PriceRuleRow x) => new(x.Id, x.ListId, x.BranchId, x.Version, x.MinimumQuantity,
        x.ValidFrom, x.ValidUntil, (PriceMethod)x.Method, x.Value, x.Increment, x.MinimumMargin);
}
