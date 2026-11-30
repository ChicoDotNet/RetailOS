using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Sales;

internal static class TrainingSaleModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TrainingSaleRow>(b =>
        {
            b.ToTable("TrainingSales");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.DeviceId).HasColumnType("TEXT");
            b.Property(x => x.ShiftId).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.AtUtc).HasColumnType("TEXT");
            b.Property(x => x.RequestHash).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.ReceiptJson).HasColumnType("TEXT").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.DeviceId, x.ShiftId });
            b.HasOne<CashShiftRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.DeviceId, x.ShiftId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SaleEventRow>(b =>
        {
            b.ToTable("SaleEvents");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.SaleId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.SaleId).HasColumnType("TEXT");
            b.Property(x => x.Payload).HasColumnType("TEXT").IsRequired();

            b.HasOne<TrainingSaleRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.SaleId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class TrainingSaleRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid DeviceId { get; set; }
    public Guid ShiftId { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset AtUtc { get; set; }
    public string RequestHash { get; set; } = "";
    public string ReceiptJson { get; set; } = "";
}
internal sealed class SaleEventRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid SaleId { get; set; }
    public string Payload { get; set; } = "";
}
