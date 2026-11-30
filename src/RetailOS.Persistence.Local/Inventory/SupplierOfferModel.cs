using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Inventory;

internal static class SupplierOfferModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SupplierOfferRow>(b =>
        {
            b.ToTable("SupplierOffers");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.ProductId, x.SupplierId, x.Reference }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasIndex(x => new { x.TenantId, x.SupplierId });
            b.HasOne<Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<SupplierRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class SupplierOfferRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public Guid SupplierId { get; set; }
    public string Reference { get; set; } = "";
    public decimal UnitCost { get; set; }
    public decimal MinimumQuantity { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidUntil { get; set; }
    public int LeadDays { get; set; }
    public string PurchaseUnit { get; set; } = "";
    public decimal PurchaseFactorToStock { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public string? WithdrawalReason { get; set; }
    public Guid? WithdrawnBy { get; set; }
    public DateTimeOffset? WithdrawnAtUtc { get; set; }
}
