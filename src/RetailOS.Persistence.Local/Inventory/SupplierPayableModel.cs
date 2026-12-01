using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Inventory;

internal static class SupplierPayableModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SupplierPayableRow>(b =>
        {
            b.ToTable("SupplierPayables");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ReceiptId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.SupplierId, x.Reference }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.SupplierId });
            b.HasOne<PurchaseReceiptRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.ReceiptId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierPayableReceiptRow>(b =>
        {
            b.ToTable("SupplierPayableReceipts");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.ReceiptId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.PayableId });
            b.HasOne<SupplierPayableRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.PayableId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PurchaseReceiptRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.ReceiptId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierCreditRow>(b =>
        {
            b.ToTable("SupplierCredits");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.PayableId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ReturnId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.SupplierId, x.Reference }).IsUnique();
            b.HasOne<SupplierPayableRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.PayableId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SupplierReturnRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.ReturnId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SupplierPaymentRow>(b =>
        {
            b.ToTable("SupplierPayments");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.PayableId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.PayableId, x.Reference }).IsUnique();
            b.HasOne<SupplierPayableRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.PayableId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class SupplierPayableRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid SupplierId { get; set; }
    public string Reference { get; set; } = "";
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal NetAmount { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}
internal sealed class SupplierPaymentRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid PayableId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public string Method { get; set; } = "";
    public string Reference { get; set; } = "";
    public Guid RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

internal sealed class SupplierCreditRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid PayableId { get; set; }
    public Guid ReturnId { get; set; }
    public Guid SupplierId { get; set; }
    public string Reference { get; set; } = "";
    public DateOnly IssueDate { get; set; }
    public decimal Amount { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

internal sealed class SupplierPayableReceiptRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid PayableId { get; set; }
}
