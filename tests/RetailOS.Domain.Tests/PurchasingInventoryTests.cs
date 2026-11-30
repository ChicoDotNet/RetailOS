using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Domain.Inventory;
using RetailOS.Domain.Purchasing;

namespace RetailOS.Domain.Tests;

[TestClass]
public sealed class PurchasingInventoryTests
{
    /// <summary>Verifies: Purchase Order Accepts Partial Receipts And Closes Only When Fully Received.</summary>
    [TestMethod]
    public void PurchaseOrderAcceptsPartialReceiptsAndClosesOnlyWhenFullyReceived()
    {
        var order = PurchaseOrder.Create(Guid.NewGuid(), Guid.NewGuid(), [
            new PurchaseOrderLine(Guid.NewGuid(), Guid.NewGuid(), 1, "caja", 12m, 10m, 0m, 240m),
            new PurchaseOrderLine(Guid.NewGuid(), Guid.NewGuid(), 1, "kg", 1m, 5m, 0m, 180m)
        ]);
        Assert.AreEqual(PurchaseOrderStatus.Open, order.Status);
        var first = order.Receive(order.Lines[0].Id, 4m);
        Assert.AreEqual(PurchaseOrderStatus.PartiallyReceived, first.Status);
        Assert.AreEqual(48m, first.Lines[0].ReceivedStockQuantity);
        Assert.AreEqual(20m, first.Lines[0].CostPerStockUnit);
        var second = first.Receive(first.Lines[0].Id, 6m);
        Assert.AreEqual(PurchaseOrderStatus.PartiallyReceived, second.Status);
        var complete = second.Receive(second.Lines[1].Id, 5m);
        Assert.AreEqual(PurchaseOrderStatus.Received, complete.Status);
        Assert.AreEqual(0m, complete.Lines[0].RemainingQuantity);
    }

    /// <summary>Verifies: Purchase Order Rejects Invalid Lines And Over Receipt.</summary>
    [TestMethod]
    public void PurchaseOrderRejectsInvalidLinesAndOverReceipt()
    {
        var lineId = Guid.NewGuid();
        var line = new PurchaseOrderLine(lineId, Guid.NewGuid(), 1, "caja", 12m, 2m, 0m, 240m);
        var order = PurchaseOrder.Create(Guid.NewGuid(), Guid.NewGuid(), [line]);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => order.Receive(lineId, 0m));
        Assert.ThrowsException<InvalidOperationException>(() => order.Receive(lineId, 2.01m));
        Assert.ThrowsException<ArgumentException>(() => PurchaseOrder.Create(Guid.NewGuid(), Guid.NewGuid(), []));
        Assert.ThrowsException<ArgumentException>(() => PurchaseOrder.Create(Guid.NewGuid(), Guid.NewGuid(), [line, line]));
        Assert.ThrowsException<ArgumentException>(() => new PurchaseOrderLine(Guid.NewGuid(), Guid.NewGuid(), 0, "kg", 1, 1, 0, 1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new PurchaseOrderLine(Guid.NewGuid(), Guid.NewGuid(), 1, "kg", 0, 1, 0, 1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new PurchaseOrderLine(Guid.NewGuid(), Guid.NewGuid(), 1, "kg", 1, 0, 0, 1));
    }

    /// <summary>Verifies: Stock Movements Use Signed Quantities And Prevent Negative Balances.</summary>
    [TestMethod]
    public void StockMovementsUseSignedQuantitiesAndPreventNegativeBalances()
    {
        var balance = new StockBalance(0m);
        var opening = StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), InventoryMovementKind.Opening, 12m, 20m, null, "Conteo inicial", Guid.NewGuid(), DateTimeOffset.UtcNow);
        balance = balance.Apply(opening);
        Assert.AreEqual(12m, balance.Quantity);
        var adjustment = StockMovement.Create(Guid.NewGuid(), opening.ProductId, InventoryMovementKind.AdjustmentOut, 2m, null, null, "Merma", Guid.NewGuid(), DateTimeOffset.UtcNow);
        balance = balance.Apply(adjustment);
        Assert.AreEqual(10m, balance.Quantity);
        Assert.ThrowsException<InvalidOperationException>(() => balance.Apply(adjustment with { QuantityDelta = -11m }));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), InventoryMovementKind.Opening, 0m, null, null, "Inicial", Guid.NewGuid(), DateTimeOffset.UtcNow));
        Assert.ThrowsException<ArgumentException>(() => StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), InventoryMovementKind.AdjustmentOut, 1m, null, null, "", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    /// <summary>Verifies: Purchase Receipt Movement Must Have Reference And Positive Quantity.</summary>
    [TestMethod]
    public void PurchaseReceiptMovementMustHaveReferenceAndPositiveQuantity()
    {
        Assert.ThrowsException<ArgumentException>(() => StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), InventoryMovementKind.PurchaseReceipt, 1m, 10m, null, null, Guid.NewGuid(), DateTimeOffset.UtcNow));
        var movement = StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), InventoryMovementKind.PurchaseReceipt, 1m, 10m, Guid.NewGuid(), null, Guid.NewGuid(), DateTimeOffset.UtcNow);
        Assert.AreEqual(1m, movement.QuantityDelta);
    }

    /// <summary>Checks exact threshold, purchase increment rounding, no reorder above threshold and invalid inputs.</summary>
    [TestMethod]
    public void ReplenishmentHonorsThresholdAndPurchaseIncrement()
    {
        Assert.AreEqual(3m, Replenishment.Suggest(24m, 30m, 50m, 12m, 1m));
        Assert.AreEqual(2m, Replenishment.Suggest(30m, 30m, 50m, 12m, 1m));
        Assert.AreEqual(0m, Replenishment.Suggest(31m, 30m, 50m, 12m, 1m));
        Assert.AreEqual(2.5m, Replenishment.Suggest(8m, 10m, 13m, 2m, .25m));
        Assert.AreEqual(0m, Replenishment.Suggest(10m, 10m, 10m, 1m, 1m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => Replenishment.Suggest(1m, 20m, 10m, 1m, 1m));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => Replenishment.Suggest(1m, 10m, 20m, 0m, 1m));
    }
}
