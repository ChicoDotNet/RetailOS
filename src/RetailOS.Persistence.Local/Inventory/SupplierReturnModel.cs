using Microsoft.EntityFrameworkCore;
namespace RetailOS.Persistence.Local.Inventory;
internal static class SupplierReturnModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SupplierReturnRow>(b =>
        {
            b.ToTable("SupplierReturns");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ReceiptId, x.ReceiptLineId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.MovementId }).IsUnique();
            b.HasOne<PurchaseReceiptLineRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.ReceiptId, x.ReceiptLineId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<StockLedgerRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.MovementId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class SupplierReturnRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid ReceiptLineId { get; set; }
    public Guid OrderId { get; set; }
    public Guid OrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string PurchaseUnit { get; set; } = "";
    public decimal StockQuantity { get; set; }
    public decimal UnitCostPerPurchaseUnit { get; set; }
    public decimal NetAmount { get; set; }
    public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public Guid MovementId { get; set; }
}
