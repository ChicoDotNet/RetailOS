using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Sales;

internal static class TrainingRefundModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TrainingRefundRow>(b =>
        {
            b.ToTable("TrainingRefunds");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.SaleId).HasColumnType("TEXT");
            b.Property(x => x.DeviceId).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.AtUtc).HasColumnType("TEXT");
            b.Property(x => x.Reason).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.Restock).HasColumnType("INTEGER");
            b.Property(x => x.ReceiptJson).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.EventJson).HasColumnType("TEXT").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SaleId }).IsUnique();
            b.HasOne<TrainingSaleRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.SaleId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class TrainingRefundRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid SaleId { get; set; }
    public Guid DeviceId { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset AtUtc { get; set; }
    public string Reason { get; set; } = "";
    public bool Restock { get; set; }
    public string ReceiptJson { get; set; } = "";
    public string EventJson { get; set; } = "";
}
