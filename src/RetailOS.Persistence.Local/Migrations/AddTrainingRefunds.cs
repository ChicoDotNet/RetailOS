using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129060000_AddTrainingRefunds")]
public sealed class AddTrainingRefunds : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("TrainingRefunds", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            SaleId = table.Column<Guid>(type: "TEXT", nullable: false),
            DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            AtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            Reason = table.Column<string>(type: "TEXT", nullable: false),
            Restock = table.Column<bool>(type: "INTEGER", nullable: false),
            ReceiptJson = table.Column<string>(type: "TEXT", nullable: false),
            EventJson = table.Column<string>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_TrainingRefunds", x => new { x.TenantId, x.BranchId, x.Id });
            table.ForeignKey("FK_TrainingRefunds_TrainingSales_TenantId_BranchId_SaleId", x => new { x.TenantId, x.BranchId, x.SaleId }, "TrainingSales", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_TrainingRefunds_TenantId_BranchId_SaleId", "TrainingRefunds", new[] { "TenantId", "BranchId", "SaleId" }, unique: true);
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("TrainingRefunds");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => TrainingRefundMigrationModel.Build(modelBuilder);
}
internal static class TrainingRefundMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        TrainingSaleMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.TrainingRefundRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("SaleId").HasColumnType("TEXT");
            b.Property<Guid>("DeviceId").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("AtUtc").HasColumnType("TEXT");
            b.Property<string>("Reason").HasColumnType("TEXT").IsRequired();
            b.Property<bool>("Restock").HasColumnType("INTEGER");
            b.Property<string>("ReceiptJson").HasColumnType("TEXT").IsRequired();
            b.Property<string>("EventJson").HasColumnType("TEXT").IsRequired();
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "SaleId").IsUnique();
            b.ToTable("TrainingRefunds");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.TrainingRefundRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Sales.TrainingSaleRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "SaleId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
