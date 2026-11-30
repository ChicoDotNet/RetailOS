using Microsoft.EntityFrameworkCore;
namespace RetailOS.Persistence.Local.Inventory;

internal static class ProcurementModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductSupplierRow>(b =>
        {
            b.ToTable("ProductSuppliers");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.ProductId, x.SupplierId });
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.SupplierId });
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<RequestOfferRow>(b =>
        {
            b.ToTable("RequestOffers");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.OfferId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.RequestId });
            b.HasOne<SupplierOfferRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.OfferId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ProcurementRequestRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.RequestId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ProcurementRequestRow>(b =>
        {
            b.ToTable("ProcurementRequests");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ProductId });
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class ProductSupplierRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid ProductId { get; set; }
    public Guid SupplierId { get; set; }
    public string? SupplierSku { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}
internal sealed class ProcurementRequestRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public string Sku { get; set; } = "";
    public string ProductName { get; set; } = "";
    public decimal Quantity { get; set; }
    public string PurchaseUnit { get; set; } = "";
    public decimal PurchaseFactorToStock { get; set; }
    public DateOnly ResponseDeadline { get; set; }
    public string Purpose { get; set; } = "";
    public string CandidatesJson { get; set; } = "";
    public int Status { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? ReleasedBy { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public string? ReleaseReason { get; set; }
    public Guid? CompletedBy { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? CompletionReason { get; set; }
}

internal sealed class RequestOfferRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid OfferId { get; set; }
    public Guid RequestId { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}
