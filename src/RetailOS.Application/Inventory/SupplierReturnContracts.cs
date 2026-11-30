using RetailOS.Application.Catalog;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Application.Inventory;

public sealed record SupplierReturnCommand(Guid ReturnId, Guid SupplierId, Guid ProductId, int ProductVersion,
    decimal Quantity, Guid PurchaseReceiptId, string Reason, DateTimeOffset OccurredAtUtc);

public sealed record SupplierReturnInfo(Guid Id, Guid SupplierId, Guid ProductId, Guid PurchaseReceiptId,
    decimal QuantityDelta, string Reason, Guid ActorId, DateTimeOffset OccurredAtUtc);

public interface ISupplierReturnRepository
{
    /// <summary>Returns stock to the supplier against a specific purchase receipt using an idempotent return identifier.</summary>
    Task<InventoryResult<SupplierReturnInfo>> ReturnAsync(CatalogActor actor, BranchScope scope,
        SupplierReturnCommand command, CancellationToken ct = default);

    /// <summary>Lists recent supplier returns for a product in the authenticated branch.</summary>
    Task<IReadOnlyList<SupplierReturnInfo>> ListAsync(Guid tenantId, Guid branchId, Guid productId,
        int limit, CancellationToken ct = default);
}

public sealed class SupplierReturnService(ILocalIdentity identity, ISupplierReturnRepository repository)
{
    /// <summary>Records a supplier return only when the user can manage purchasing and record inventory in the same branch.</summary>
    public async Task<InventoryResult<SupplierReturnInfo>> ReturnAsync(string token, SupplierReturnCommand command,
        CancellationToken ct = default)
    {
        var purchasing = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        var inventory = await identity.AuthorizeAsync(token, LocalPermission.RecordInventory, ct);
        if (purchasing is null || inventory is null || purchasing.UserId != inventory.UserId ||
            purchasing.Installation.Scope != inventory.Installation.Scope)
            return new(InventoryStatus.Denied, null);
        if (command is null || command.ReturnId == Guid.Empty || command.SupplierId == Guid.Empty ||
            command.ProductId == Guid.Empty || command.ProductVersion <= 0 || command.Quantity <= 0 ||
            command.PurchaseReceiptId == Guid.Empty || command.OccurredAtUtc == default ||
            string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 250)
            return new(InventoryStatus.Invalid, null);
        return await repository.ReturnAsync(new(purchasing.Installation.Scope.TenantId, purchasing.UserId),
            purchasing.Installation.Scope, command with { Reason = command.Reason.Trim() }, ct);
    }

    /// <summary>Lists supplier returns for a product after validating purchasing permissions.</summary>
    public async Task<InventoryResult<IReadOnlyList<SupplierReturnInfo>>> ListAsync(string token, Guid productId,
        int limit = 200, CancellationToken ct = default)
    {
        var session = await identity.AuthorizeAsync(token, LocalPermission.ManagePurchasing, ct);
        if (session is null) return new(InventoryStatus.Denied, null);
        if (productId == Guid.Empty || limit is < 1 or > 500) return new(InventoryStatus.Invalid, null);
        return new(InventoryStatus.Success, await repository.ListAsync(session.Installation.Scope.TenantId,
            session.Installation.Scope.BranchId, productId, limit, ct));
    }
}
