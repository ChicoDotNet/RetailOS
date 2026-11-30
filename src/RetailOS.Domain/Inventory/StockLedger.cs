namespace RetailOS.Domain.Inventory;

public enum InventoryMovementKind { Opening = 1, PurchaseReceipt = 2, AdjustmentIn = 3, AdjustmentOut = 4, Sale = 5 }

public sealed record StockMovement(
    Guid Id, Guid ProductId, InventoryMovementKind Kind, decimal QuantityDelta,
    decimal? CostPerStockUnit, Guid? ReferenceId, string? Reason, Guid ActorId, DateTimeOffset OccurredAtUtc)
{
    public static StockMovement Create(Guid id, Guid productId, InventoryMovementKind kind, decimal quantity,
        decimal? costPerStockUnit, Guid? referenceId, string? reason, Guid actorId, DateTimeOffset occurredAtUtc)
    {
        if (id == Guid.Empty || productId == Guid.Empty || actorId == Guid.Empty || !Enum.IsDefined(kind))
            throw new ArgumentException("Movement, product, actor and kind are required.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (costPerStockUnit is < 0m) throw new ArgumentOutOfRangeException(nameof(costPerStockUnit));
        if ((kind is InventoryMovementKind.PurchaseReceipt or InventoryMovementKind.Sale) && (!referenceId.HasValue || referenceId.Value == Guid.Empty))
            throw new ArgumentException("A purchase receipt or sale requires a reference.", nameof(referenceId));
        if (kind is not (InventoryMovementKind.PurchaseReceipt or InventoryMovementKind.Sale) && referenceId is not null)
            throw new ArgumentException("Only purchase receipts and sales carry a source reference.", nameof(referenceId));
        if ((kind is InventoryMovementKind.Opening or InventoryMovementKind.AdjustmentIn or InventoryMovementKind.AdjustmentOut) &&
            string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Opening and adjustment movements require a reason.", nameof(reason));
        var delta = kind is InventoryMovementKind.AdjustmentOut or InventoryMovementKind.Sale ? -quantity : quantity;
        return new(id, productId, kind, delta, costPerStockUnit, referenceId, reason?.Trim(), actorId, occurredAtUtc.ToUniversalTime());
    }
}

public sealed record StockBalance(decimal Quantity)
{
    public StockBalance Apply(StockMovement movement)
    {
        ArgumentNullException.ThrowIfNull(movement);
        var next = checked(Quantity + movement.QuantityDelta);
        if (next < 0m) throw new InvalidOperationException("Insufficient stock.");
        return new(next);
    }
}
