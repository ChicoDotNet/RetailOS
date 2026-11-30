using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace RetailOS.Persistence.Local.Inventory;

internal static class InventoryModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WarehouseRow>(b =>
        {
            b.ToTable("InventoryWarehouses");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.Name).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.NormalizedName).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.IsDefault).HasColumnType("INTEGER");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.NormalizedName }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.IsDefault }).IsUnique().HasFilter("IsDefault = 1");
        });
        modelBuilder.Entity<SupplierRow>(b =>
        {
            b.ToTable("Suppliers");
            b.HasKey(x => new { x.TenantId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.Name).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.NormalizedName).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.TaxId).HasColumnType("TEXT");
            b.Property(x => x.Phone).HasColumnType("TEXT");
            b.Property(x => x.Email).HasColumnType("TEXT");
            b.Property(x => x.Active).HasColumnType("INTEGER");
            b.Property(x => x.CreatedBy).HasColumnType("TEXT");
            b.Property(x => x.CreatedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
        });
        modelBuilder.Entity<PurchaseOrderRow>(b =>
        {
            b.ToTable("PurchaseOrders");
            b.HasIndex(x => new { x.TenantId, x.SupplierId });
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.SupplierId).HasColumnType("TEXT");
            b.Property(x => x.Number).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.Status).HasColumnType("INTEGER");
            b.Property(x => x.CreatedBy).HasColumnType("TEXT");
            b.Property(x => x.CreatedAtUtc).HasColumnType("TEXT");
            b.Property(x => x.UpdatedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Number }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SupplierId });
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PurchaseOrderLineRow>(b =>
        {
            b.ToTable("PurchaseOrderLines");
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasKey(x => new { x.TenantId, x.BranchId, x.OrderId, x.LineId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.OrderId).HasColumnType("TEXT");
            b.Property(x => x.LineId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.ProductVersion).HasColumnType("INTEGER");
            b.Property(x => x.PurchaseUnitSymbol).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.PurchaseFactorToStock).HasColumnType("TEXT");
            b.Property(x => x.OrderedQuantity).HasColumnType("TEXT");
            b.Property(x => x.ReceivedQuantity).HasColumnType("TEXT");
            b.Property(x => x.UnitCostPerPurchaseUnit).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ProductId });
            b.HasOne<PurchaseOrderRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.OrderId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<InventoryBalanceRow>(b =>
        {
            b.ToTable("InventoryBalances");
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasKey(x => new { x.TenantId, x.BranchId, x.WarehouseId, x.ProductId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.WarehouseId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.Quantity).HasColumnType("TEXT");
            b.Property(x => x.UpdatedAtUtc).HasColumnType("TEXT");
            b.Property(x => x.Version).HasColumnType("INTEGER").IsConcurrencyToken();
            b.HasOne<WarehouseRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.WarehouseId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<StockLedgerRow>(b =>
        {
            b.ToTable("StockLedger");
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasKey(x => new { x.TenantId, x.BranchId, x.MovementId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.MovementId).HasColumnType("TEXT");
            b.Property(x => x.WarehouseId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.Kind).HasColumnType("INTEGER");
            b.Property(x => x.QuantityDelta).HasColumnType("TEXT");
            b.Property(x => x.CostPerStockUnit).HasColumnType("TEXT");
            b.Property(x => x.ReferenceId).HasColumnType("TEXT");
            b.Property(x => x.Reason).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.OccurredAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.WarehouseId, x.ProductId, x.OccurredAtUtc });
            b.HasOne<WarehouseRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.WarehouseId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PurchaseReceiptRow>(b =>
        {
            b.ToTable("PurchaseReceipts");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.ReceiptId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.ReceiptId).HasColumnType("TEXT");
            b.Property(x => x.OrderId).HasColumnType("TEXT");
            b.Property(x => x.PayloadHash).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.CreatedBy).HasColumnType("TEXT");
            b.Property(x => x.CreatedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.OrderId });
            b.HasOne<PurchaseOrderRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.OrderId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PurchaseReceiptLineRow>(b =>
        {
            b.ToTable("PurchaseReceiptLines");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.MovementId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.OrderId, x.OrderLineId });
            b.HasKey(x => new { x.TenantId, x.BranchId, x.ReceiptId, x.LineId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.ReceiptId).HasColumnType("TEXT");
            b.Property(x => x.LineId).HasColumnType("TEXT");
            b.Property(x => x.OrderId).HasColumnType("TEXT");
            b.Property(x => x.OrderLineId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.PurchaseQuantity).HasColumnType("TEXT");
            b.Property(x => x.StockQuantity).HasColumnType("TEXT");
            b.Property(x => x.UnitCostPerStockUnit).HasColumnType("TEXT");
            b.Property(x => x.MovementId).HasColumnType("TEXT");
            b.HasOne<PurchaseReceiptRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.ReceiptId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PurchaseOrderLineRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.OrderId, x.OrderLineId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<StockLedgerRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.MovementId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierProductTermsRow>(b =>
        {
            b.ToTable("SupplierProductTerms");
            b.HasKey(x => new { x.TenantId, x.SupplierId, x.ProductId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.SupplierId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.ProductVersion).HasColumnType("INTEGER");
            b.Property(x => x.SupplierSku).HasColumnType("TEXT");
            b.Property(x => x.UnitCostPerPurchaseUnit).HasColumnType("TEXT");
            b.Property(x => x.MinimumOrderQuantity).HasColumnType("TEXT");
            b.Property(x => x.LeadTimeDays).HasColumnType("INTEGER");
            b.Property(x => x.Preferred).HasColumnType("INTEGER");
            b.Property(x => x.Active).HasColumnType("INTEGER");
            b.Property(x => x.Version).HasColumnType("INTEGER").IsConcurrencyToken();
            b.Property(x => x.UpdatedBy).HasColumnType("TEXT");
            b.Property(x => x.UpdatedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.ProductId, x.Preferred }).IsUnique()
                .HasFilter("Preferred = 1 AND Active = 1");
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierCostHistoryRow>(b =>
        {
            b.ToTable("SupplierCostHistory");
            b.HasKey(x => x.Sequence);
            b.Property(x => x.Sequence).ValueGeneratedOnAdd().HasColumnType("INTEGER");
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.SupplierId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.TermsVersion).HasColumnType("INTEGER");
            b.Property(x => x.UnitCostPerPurchaseUnit).HasColumnType("TEXT");
            b.Property(x => x.MinimumOrderQuantity).HasColumnType("TEXT");
            b.Property(x => x.LeadTimeDays).HasColumnType("INTEGER");
            b.Property(x => x.Preferred).HasColumnType("INTEGER");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.ChangedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.SupplierId, x.ProductId, x.ChangedAtUtc });
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierInvoiceRow>(b =>
        {
            b.ToTable("SupplierInvoices");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.SupplierId).HasColumnType("TEXT");
            b.Property(x => x.Reference).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.NormalizedReference).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.IssuedAtUtc).HasColumnType("TEXT");
            b.Property(x => x.DueAtUtc).HasColumnType("TEXT");
            b.Property(x => x.Total).HasColumnType("TEXT");
            b.Property(x => x.Paid).HasColumnType("TEXT");
            b.Property(x => x.Status).HasColumnType("INTEGER");
            b.Property(x => x.PurchaseOrderId).HasColumnType("TEXT");
            b.Property(x => x.Version).HasColumnType("INTEGER").IsConcurrencyToken();
            b.Property(x => x.CreatedBy).HasColumnType("TEXT");
            b.Property(x => x.CreatedAtUtc).HasColumnType("TEXT");
            b.Property(x => x.UpdatedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SupplierId, x.NormalizedReference }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.SupplierId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.PurchaseOrderId });
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PurchaseOrderRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.PurchaseOrderId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierPaymentRow>(b =>
        {
            b.ToTable("SupplierPayments");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.InvoiceId).HasColumnType("TEXT");
            b.Property(x => x.Amount).HasColumnType("TEXT");
            b.Property(x => x.PaidAtUtc).HasColumnType("TEXT");
            b.Property(x => x.Method).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.Reference).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.CreatedAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.InvoiceId, x.PaidAtUtc });
            b.HasOne<SupplierInvoiceRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierReturnRow>(b =>
        {
            b.ToTable("SupplierReturns");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.SupplierId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.ProductVersion).HasColumnType("INTEGER");
            b.Property(x => x.PurchaseReceiptId).HasColumnType("TEXT");
            b.Property(x => x.Quantity).HasColumnType("TEXT");
            b.Property(x => x.Reason).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.OccurredAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.SupplierId });
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.PurchaseReceiptId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ProductId, x.OccurredAtUtc });
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PurchaseReceiptRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.PurchaseReceiptId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

internal sealed class SupplierReturnRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public Guid PurchaseReceiptId { get; set; }
    public decimal Quantity { get; set; }
    public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

internal sealed class SupplierInvoiceRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public string Reference { get; set; } = "";
    public string NormalizedReference { get; set; } = "";
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset DueAtUtc { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public int Status { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public int Version { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

internal sealed class SupplierPaymentRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset PaidAtUtc { get; set; }
    public string Method { get; set; } = "";
    public string? Reference { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

internal sealed class SupplierProductTermsRow
{
    public Guid TenantId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public string? SupplierSku { get; set; }
    public decimal UnitCostPerPurchaseUnit { get; set; }
    public decimal MinimumOrderQuantity { get; set; }
    public int LeadTimeDays { get; set; }
    public bool Preferred { get; set; }
    public bool Active { get; set; }
    public int Version { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

internal sealed class SupplierCostHistoryRow
{
    public long Sequence { get; set; }
    public Guid TenantId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid ProductId { get; set; }
    public int TermsVersion { get; set; }
    public decimal UnitCostPerPurchaseUnit { get; set; }
    public decimal MinimumOrderQuantity { get; set; }
    public int LeadTimeDays { get; set; }
    public bool Preferred { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; }
}

internal sealed class WarehouseRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public bool IsDefault { get; set; }
}
internal sealed class SupplierRow
{
    public Guid TenantId { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public string? TaxId { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool Active { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
internal sealed class PurchaseOrderRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public string Number { get; set; } = "";
    public int Status { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
internal sealed class PurchaseOrderLineRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid OrderId { get; set; }
    public Guid LineId { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public string PurchaseUnitSymbol { get; set; } = "";
    public decimal PurchaseFactorToStock { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal UnitCostPerPurchaseUnit { get; set; }
}
internal sealed class InventoryBalanceRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public int Version { get; set; }
}
internal sealed class StockLedgerRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid MovementId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public int Kind { get; set; }
    public decimal QuantityDelta { get; set; }
    public decimal? CostPerStockUnit { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Reason { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}
internal sealed class PurchaseReceiptRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid OrderId { get; set; }
    public string PayloadHash { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
internal sealed class PurchaseReceiptLineRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid LineId { get; set; }
    public Guid OrderId { get; set; }
    public Guid OrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public decimal PurchaseQuantity { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal UnitCostPerStockUnit { get; set; }
    public Guid MovementId { get; set; }
}
