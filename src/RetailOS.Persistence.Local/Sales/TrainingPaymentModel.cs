using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Sales;

internal static class TrainingPaymentModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TrainingPaymentReferenceRow>(b =>
        {
            b.ToTable("TrainingPaymentReferences");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Reference });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Reference).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.SaleId).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SaleId });
            b.HasOne<TrainingSaleRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.SaleId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class TrainingPaymentReferenceRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string Reference { get; set; } = "";
    public Guid SaleId { get; set; }
}
