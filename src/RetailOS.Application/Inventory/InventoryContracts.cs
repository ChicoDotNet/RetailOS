using RetailOS.Application.Catalog;
using RetailOS.Contracts.Inventory;
using RetailOS.Domain.Purchasing;
using RetailOS.Domain.Inventory;

namespace RetailOS.Application.Inventory;

public sealed record SupplierDraft(string Name, string? TaxId = null, string? Phone = null, string? Email = null);
public sealed record SupplierInfo(Guid Id, string Name, string? TaxId, string? Phone, string? Email, bool Active);
public sealed record PurchaseOrderLineDraft(Guid ProductId, int ProductVersion, decimal Quantity, decimal UnitCostPerPurchaseUnit);
public sealed record PurchaseOrderDraft(Guid SupplierId, IReadOnlyList<PurchaseOrderLineDraft> Lines, Guid? OrderId = null);
public sealed record PurchaseOrderLineInfo(Guid Id, Guid ProductId, string Sku, string ProductName, int ProductVersion,
    string PurchaseUnit, decimal PurchaseFactorToStock, decimal OrderedQuantity, decimal ReceivedQuantity,
    decimal UnitCostPerPurchaseUnit);
public sealed record PurchaseOrderInfo(Guid Id, string Number, Guid SupplierId, string SupplierName,
    PurchaseOrderStatus Status, IReadOnlyList<PurchaseOrderLineInfo> Lines, DateTimeOffset CreatedAtUtc,
    string? CancellationReason = null, Guid? CancelledBy = null, DateTimeOffset? CancelledAtUtc = null);
public sealed record ReceiptLineDraft(Guid OrderLineId, decimal Quantity);
public sealed record ReceiptCommand(Guid ReceiptId, Guid OrderId, IReadOnlyList<ReceiptLineDraft> Lines, DateTimeOffset ReceivedAtUtc);
/// <summary>Immutable receipt quantities and purchase-unit costs; amounts are net MXN before taxes.</summary>
public sealed record PurchaseReceiptLineInfo(Guid OrderLineId, Guid ProductId, decimal PurchaseQuantity, decimal StockQuantity,
    string PurchaseUnit, decimal UnitCostPerPurchaseUnit)
{
    public decimal NetTotal => PurchaseQuantity * UnitCostPerPurchaseUnit;
}
/// <summary>Recorded receipt, not a supplier invoice or payment obligation.</summary>
public sealed record PurchaseReceiptInfo(Guid Id, Guid OrderId, DateTimeOffset RecordedAtUtc, Guid RecordedBy,
    IReadOnlyList<PurchaseReceiptLineInfo> Lines)
{
    public decimal NetTotal => decimal.Round(Lines.Sum(x => x.NetTotal), 2, MidpointRounding.AwayFromZero);
}
/// <summary>Historical received cost in the purchase and stock units frozen at reception, before taxes.</summary>
public sealed record PurchaseCostObservation(Guid ReceiptId, Guid OrderId, Guid SupplierId, string SupplierName,
    DateTimeOffset RecordedAtUtc, int ProductVersion, string PurchaseUnit, decimal PurchaseFactorToStock,
    decimal PurchaseQuantity, decimal StockQuantity, decimal UnitCostPerPurchaseUnit, decimal UnitCostPerStockUnit);
public sealed record StockAdjustmentDraft(Guid MovementId, Guid ProductId, int ProductVersion,
    InventoryMovementKind Kind, decimal Quantity, decimal? CostPerStockUnit, string Reason, DateTimeOffset OccurredAtUtc);
public sealed record StockInfo(Guid ProductId, string Sku, string ProductName, string Unit, string Warehouse,
    decimal Quantity, DateTimeOffset UpdatedAtUtc);
public sealed record StockMovementInfo(Guid Id, InventoryMovementKind Kind, decimal QuantityDelta, string Unit,
    decimal? CostPerStockUnit, Guid? ReferenceId, string? Reason, Guid ActorId, DateTimeOffset OccurredAtUtc);

public enum InventoryStatus { Success, Denied, Invalid, Duplicate, NotFound, VersionConflict, InsufficientStock, Conflict, AlreadyRecorded }
public sealed record InventoryResult<T>(InventoryStatus Status, T? Value) where T : class;

public interface IInventoryPurchasingRepository
{
    /// <summary>Creates a supplier in the authorized tenant.</summary>
    Task<InventoryResult<SupplierInfo>> CreateSupplierAsync(CatalogActor actor, SupplierDraft draft, CancellationToken ct = default);
    /// <summary>Lists active suppliers for the tenant.</summary>
    Task<IReadOnlyList<SupplierInfo>> ListSuppliersAsync(Guid tenantId, CancellationToken ct = default);
    /// <summary>Creates a purchase order for the authorized branch with validated product versions.</summary>
    Task<InventoryResult<PurchaseOrderInfo>> CreateOrderAsync(CatalogActor actor, Guid branchId, PurchaseOrderDraft draft, CancellationToken ct = default);
    /// <summary>Cancels an unreceived order in the authenticated branch and records its actor and reason.</summary>
    Task<InventoryResult<PurchaseOrderInfo>> CancelOrderAsync(CatalogActor actor, Guid branchId, Guid orderId, string reason, CancellationToken ct = default);
    /// <summary>Lists purchase orders in the branch.</summary>
    Task<IReadOnlyList<PurchaseOrderInfo>> ListOrdersAsync(Guid tenantId, Guid branchId, CancellationToken ct = default);
    /// <summary>Records a purchase receipt and corresponding stock movements, using the receipt identifier to prevent duplication.</summary>
    Task<InventoryResult<PurchaseOrderInfo>> ReceiveAsync(CatalogActor actor, BranchScope scope, ReceiptCommand command, CancellationToken ct = default);
    /// <summary>Lists recorded receipts of an order in the specified tenant and branch.</summary>
    Task<InventoryResult<IReadOnlyList<PurchaseReceiptInfo>>> ListReceiptsAsync(Guid tenantId, Guid branchId, Guid orderId, CancellationToken ct = default);
    /// <summary>Lists recent actual receipt costs for the product and authorized branch, newest first.</summary>
    Task<InventoryResult<IReadOnlyList<PurchaseCostObservation>>> ListPurchaseCostsAsync(Guid tenantId, Guid branchId,
        Guid productId, int limit, CancellationToken ct = default);
    /// <summary>Records an authorized opening or adjustment movement without allowing negative stock.</summary>
    Task<InventoryResult<StockInfo>> AdjustAsync(CatalogActor actor, BranchScope scope, StockAdjustmentDraft draft, CancellationToken ct = default);
    /// <summary>Retrieves the stock balance of a product in the branch.</summary>
    Task<InventoryResult<StockInfo>> GetStockAsync(Guid tenantId, Guid branchId, Guid productId, CancellationToken ct = default);
    /// <summary>Retrieves a bounded list of stock ledger movements for the product.</summary>
    Task<IReadOnlyList<StockMovementInfo>> GetLedgerAsync(Guid tenantId, Guid branchId, Guid productId, int limit, CancellationToken ct = default);
}
