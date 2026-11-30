using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Sales;

internal static class CashShiftModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CashShiftRow>(b =>
        {
            b.ToTable("CashShifts");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.DeviceId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.DeviceId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.OpenedAtUtc).HasColumnType("TEXT");
            b.Property(x => x.ClosedAtUtc).HasColumnType("TEXT");
            b.Property(x => x.OpeningFloat).HasColumnType("TEXT");
            b.Property(x => x.CashIn).HasColumnType("TEXT");
            b.Property(x => x.CashOut).HasColumnType("TEXT");
            b.Property(x => x.CashSales).HasColumnType("TEXT");
            b.Property(x => x.CashRefunds).HasColumnType("TEXT");
            b.Property(x => x.Counted).HasColumnType("TEXT");
            b.Property(x => x.Version).HasColumnType("INTEGER").IsConcurrencyToken();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.DeviceId }).IsUnique().HasFilter("ClosedAtUtc IS NULL");
        });
        modelBuilder.Entity<DrawerMovementRow>(b =>
        {
            b.ToTable("DrawerMovements");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.DeviceId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.DeviceId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.ShiftId).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.Delta).HasColumnType("TEXT");
            b.Property(x => x.Reason).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.OccurredAtUtc).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.DeviceId, x.ShiftId });
            b.HasOne<CashShiftRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId, x.DeviceId, x.ShiftId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
internal sealed class CashShiftRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid DeviceId { get; set; }
    public Guid Id { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset OpenedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public decimal OpeningFloat { get; set; }
    public decimal CashIn { get; set; }
    public decimal CashOut { get; set; }
    public decimal CashSales { get; set; }
    public decimal CashRefunds { get; set; }
    public decimal? Counted { get; set; }
    public int Version { get; set; }
}
internal sealed class DrawerMovementRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid DeviceId { get; set; }
    public Guid Id { get; set; }
    public Guid ShiftId { get; set; }
    public Guid ActorId { get; set; }
    public decimal Delta { get; set; }
    public string Reason { get; set; } = "";
    public DateTimeOffset OccurredAtUtc { get; set; }
}
