using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Application.Pricing;
using RetailOS.Domain.Sales;

namespace RetailOS.Application.Sales;

public enum PosStatus { Success, Denied, Invalid, NotFound, StaleProduct, PriceUnavailable, BusyCart }
public sealed record CartSnapshot(Guid Id, Guid ListId, IReadOnlyList<CartLine> Lines, decimal Total, bool RequiresApproval, IReadOnlyList<Guid> Held);
public sealed record PosResult(PosStatus Status, CartSnapshot? Cart);

public sealed class PosSession(ILocalIdentity identity, CatalogService catalog, PriceBookService prices, string token)
{
    public Task<PosResult> OpenAsync(Guid listId, CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> ReadAsync(CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> AddCodeAsync(string code, decimal quantity, CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> SetQuantityAsync(Guid lineId, decimal quantity, CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> DiscountAsync(Guid lineId, decimal discount, CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> RemoveAsync(Guid lineId, CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> HoldAsync(CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
    public Task<PosResult> ResumeAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException("I09 RED");
}
