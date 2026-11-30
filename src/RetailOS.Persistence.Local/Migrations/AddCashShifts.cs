using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129040000_AddCashShifts")]
public sealed class AddCashShifts : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("CashShifts", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            OpenedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            ClosedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
            OpeningFloat = table.Column<decimal>(type: "TEXT", nullable: false),
            CashIn = table.Column<decimal>(type: "TEXT", nullable: false),
            CashOut = table.Column<decimal>(type: "TEXT", nullable: false),
            CashSales = table.Column<decimal>(type: "TEXT", nullable: false),
            CashRefunds = table.Column<decimal>(type: "TEXT", nullable: false),
            Counted = table.Column<decimal>(type: "TEXT", nullable: true),
            Version = table.Column<int>(type: "INTEGER", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_CashShifts", x => new { x.TenantId, x.BranchId, x.DeviceId, x.Id });
        });
        m.CreateIndex("IX_CashShifts_TenantId_BranchId_DeviceId", "CashShifts", new[] { "TenantId", "BranchId", "DeviceId" }, unique: true, filter: "ClosedAtUtc IS NULL");
        m.CreateTable("DrawerMovements", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            ShiftId = table.Column<Guid>(type: "TEXT", nullable: false),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            Delta = table.Column<decimal>(type: "TEXT", nullable: false),
            Reason = table.Column<string>(type: "TEXT", nullable: false),
            OccurredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_DrawerMovements", x => new { x.TenantId, x.BranchId, x.DeviceId, x.Id });
            table.ForeignKey("FK_DrawerMovements_CashShifts_TenantId_BranchId_DeviceId_ShiftId", x => new { x.TenantId, x.BranchId, x.DeviceId, x.ShiftId }, "CashShifts", new[] { "TenantId", "BranchId", "DeviceId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_DrawerMovements_TenantId_BranchId_DeviceId_ShiftId", "DrawerMovements", new[] { "TenantId", "BranchId", "DeviceId", "ShiftId" });
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("DrawerMovements");
        m.DropTable("CashShifts");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => CashShiftMigrationModel.Build(modelBuilder);
}

// Frozen metadata for I12, independent of subsequent runtime models.
internal static class CashShiftMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        InventoryMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.CashShiftRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("DeviceId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("OpenedAtUtc").HasColumnType("TEXT");
            b.Property<DateTimeOffset?>("ClosedAtUtc").HasColumnType("TEXT");
            b.Property<decimal>("OpeningFloat").HasColumnType("TEXT");
            b.Property<decimal>("CashIn").HasColumnType("TEXT");
            b.Property<decimal>("CashOut").HasColumnType("TEXT");
            b.Property<decimal>("CashSales").HasColumnType("TEXT");
            b.Property<decimal>("CashRefunds").HasColumnType("TEXT");
            b.Property<decimal?>("Counted").HasColumnType("TEXT");
            b.Property<int>("Version").HasColumnType("INTEGER").IsConcurrencyToken();
            b.HasKey("TenantId", "BranchId", "DeviceId", "Id");
            b.HasIndex("TenantId", "BranchId", "DeviceId").IsUnique().HasFilter("ClosedAtUtc IS NULL");
            b.ToTable("CashShifts");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.DrawerMovementRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("DeviceId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("ShiftId").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<decimal>("Delta").HasColumnType("TEXT");
            b.Property<string>("Reason").HasColumnType("TEXT").IsRequired();
            b.Property<DateTimeOffset>("OccurredAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "DeviceId", "Id");
            b.HasIndex("TenantId", "BranchId", "DeviceId", "ShiftId");
            b.ToTable("DrawerMovements");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.DrawerMovementRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Sales.CashShiftRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "DeviceId", "ShiftId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
