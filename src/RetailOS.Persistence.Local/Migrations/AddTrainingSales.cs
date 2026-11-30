using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129050000_AddTrainingSales")]
public sealed class AddTrainingSales : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("TrainingSales", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
            ShiftId = table.Column<Guid>(type: "TEXT", nullable: false),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            AtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            RequestHash = table.Column<string>(type: "TEXT", nullable: false),
            ReceiptJson = table.Column<string>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_TrainingSales", x => new { x.TenantId, x.BranchId, x.Id });
            table.ForeignKey("FK_TrainingSales_CashShifts_TenantId_BranchId_DeviceId_ShiftId", x => new { x.TenantId, x.BranchId, x.DeviceId, x.ShiftId }, "CashShifts", new[] { "TenantId", "BranchId", "DeviceId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_TrainingSales_TenantId_BranchId_DeviceId_ShiftId", "TrainingSales", new[] { "TenantId", "BranchId", "DeviceId", "ShiftId" });
        m.CreateTable("SaleEvents", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            SaleId = table.Column<Guid>(type: "TEXT", nullable: false),
            Payload = table.Column<string>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SaleEvents", x => new { x.TenantId, x.BranchId, x.SaleId });
            table.ForeignKey("FK_SaleEvents_TrainingSales_TenantId_BranchId_SaleId", x => new { x.TenantId, x.BranchId, x.SaleId }, "TrainingSales", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });

    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("SaleEvents");
        m.DropTable("TrainingSales");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => TrainingSaleMigrationModel.Build(modelBuilder);
}

internal static class TrainingSaleMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        CashShiftMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.TrainingSaleRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("DeviceId").HasColumnType("TEXT");
            b.Property<Guid>("ShiftId").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("AtUtc").HasColumnType("TEXT");
            b.Property<string>("RequestHash").HasColumnType("TEXT").IsRequired();
            b.Property<string>("ReceiptJson").HasColumnType("TEXT").IsRequired();
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "DeviceId", "ShiftId");
            b.ToTable("TrainingSales");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.SaleEventRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("SaleId").HasColumnType("TEXT");
            b.Property<string>("Payload").HasColumnType("TEXT").IsRequired();
            b.HasKey("TenantId", "BranchId", "SaleId");

            b.ToTable("SaleEvents");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.TrainingSaleRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Sales.CashShiftRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "DeviceId", "ShiftId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.SaleEventRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Sales.TrainingSaleRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "SaleId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
