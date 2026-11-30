namespace RetailOS.Domain.Purchasing;

public enum PurchaseOrderStatus { Open = 1, PartiallyReceived = 2, Received = 3, Cancelled = 4 }

public sealed record PurchaseOrderLine
{
    public Guid Id { get; }
    public Guid ProductId { get; }
    public int ProductVersion { get; }
    public string PurchaseUnitSymbol { get; }
    public decimal PurchaseFactorToStock { get; }
    public decimal OrderedQuantity { get; }
    public decimal ReceivedQuantity { get; }
    public decimal UnitCostPerPurchaseUnit { get; }
    public decimal RemainingQuantity => OrderedQuantity - ReceivedQuantity;
    public decimal ReceivedStockQuantity => ReceivedQuantity * PurchaseFactorToStock;
    public decimal CostPerStockUnit => UnitCostPerPurchaseUnit / PurchaseFactorToStock;

    /// <summary>Creates a purchase order line with a frozen product version, unit conversion and cost.</summary>
    public PurchaseOrderLine(Guid id, Guid productId, int productVersion, string purchaseUnitSymbol,
        decimal purchaseFactorToStock, decimal orderedQuantity, decimal receivedQuantity, decimal unitCostPerPurchaseUnit)
    {
        if (id == Guid.Empty || productId == Guid.Empty || productVersion <= 0 ||
            string.IsNullOrWhiteSpace(purchaseUnitSymbol) || purchaseUnitSymbol.Trim().Length > 20)
            throw new ArgumentException("Purchase line identifiers and unit snapshot are required.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(purchaseFactorToStock);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(orderedQuantity);
        ArgumentOutOfRangeException.ThrowIfNegative(receivedQuantity);
        ArgumentOutOfRangeException.ThrowIfNegative(unitCostPerPurchaseUnit);
        if (receivedQuantity > orderedQuantity) throw new ArgumentOutOfRangeException(nameof(receivedQuantity));
        _ = checked(orderedQuantity * purchaseFactorToStock);
        _ = checked(unitCostPerPurchaseUnit / purchaseFactorToStock);
        Id = id; ProductId = productId; ProductVersion = productVersion;
        PurchaseUnitSymbol = purchaseUnitSymbol.Trim(); PurchaseFactorToStock = purchaseFactorToStock;
        OrderedQuantity = orderedQuantity; ReceivedQuantity = receivedQuantity;
        UnitCostPerPurchaseUnit = unitCostPerPurchaseUnit;
    }

    internal PurchaseOrderLine Receive(decimal quantity) =>
        new(Id, ProductId, ProductVersion, PurchaseUnitSymbol, PurchaseFactorToStock, OrderedQuantity,
            checked(ReceivedQuantity + quantity), UnitCostPerPurchaseUnit);
}

public sealed class PurchaseOrder
{
    public Guid Id { get; }
    public Guid SupplierId { get; }
    public PurchaseOrderStatus Status { get; }
    public IReadOnlyList<PurchaseOrderLine> Lines { get; }

    private PurchaseOrder(Guid id, Guid supplierId, PurchaseOrderStatus status, IReadOnlyList<PurchaseOrderLine> lines)
        => (Id, SupplierId, Status, Lines) = (id, supplierId, status, lines);

    /// <summary>Creates a purchase order from validated supplier and product lines.</summary>
    public static PurchaseOrder Create(Guid id, Guid supplierId, IEnumerable<PurchaseOrderLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var items = lines.ToArray();
        if (id == Guid.Empty || supplierId == Guid.Empty || items.Length is < 1 or > 200 ||
            items.Any(x => x is null) || items.Select(x => x.Id).Distinct().Count() != items.Length ||
            items.Select(x => x.ProductId).Distinct().Count() != items.Length)
            throw new ArgumentException("A purchase order requires a supplier and 1–200 distinct product lines.");
        return new(id, supplierId, PurchaseOrderStatus.Open, Array.AsReadOnly(items));
    }

    /// <summary>Returns an order with the specified line's received quantity updated.</summary>
    public PurchaseOrder Receive(Guid lineId, decimal quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (Status is PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled)
            throw new InvalidOperationException("This order cannot receive more goods.");
        var index = -1;
        for (var i = 0; i < Lines.Count; i++) if (Lines[i].Id == lineId) { index = i; break; }
        if (index < 0) throw new KeyNotFoundException("Purchase order line not found.");
        if (quantity > Lines[index].RemainingQuantity) throw new InvalidOperationException("Receipt exceeds the remaining ordered quantity.");
        var updated = Lines.ToArray();
        updated[index] = updated[index].Receive(quantity);
        var status = updated.All(x => x.RemainingQuantity == 0m) ? PurchaseOrderStatus.Received
            : updated.Any(x => x.ReceivedQuantity > 0m) ? PurchaseOrderStatus.PartiallyReceived : PurchaseOrderStatus.Open;
        return new(Id, SupplierId, status, Array.AsReadOnly(updated));
    }

    /// <summary>Returns a canceled order if its current state permits cancellation.</summary>
    public PurchaseOrder Cancel()
    {
        if (Status != PurchaseOrderStatus.Open || Lines.Any(x => x.ReceivedQuantity != 0m))
            throw new InvalidOperationException("Only an unreceived open order can be cancelled.");
        return new(Id, SupplierId, PurchaseOrderStatus.Cancelled, Lines);
    }
}
