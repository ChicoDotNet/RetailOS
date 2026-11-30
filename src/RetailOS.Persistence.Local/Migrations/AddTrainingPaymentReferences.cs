using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129070000_AddTrainingPaymentReferences")]
public sealed class AddTrainingPaymentReferences : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("TrainingPaymentReferences", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Reference = table.Column<string>(type: "TEXT", nullable: false),
            SaleId = table.Column<Guid>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_TrainingPaymentReferences", x => new { x.TenantId, x.BranchId, x.Reference });
            table.ForeignKey("FK_TrainingPaymentReferences_TrainingSales_TenantId_BranchId_SaleId", x => new { x.TenantId, x.BranchId, x.SaleId }, "TrainingSales", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_TrainingPaymentReferences_TenantId_BranchId_SaleId", "TrainingPaymentReferences", new[] { "TenantId", "BranchId", "SaleId" });
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("TrainingPaymentReferences");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => TrainingPaymentMigrationModel.Build(modelBuilder);
}
internal static class TrainingPaymentMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        TrainingRefundMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.TrainingPaymentReferenceRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<string>("Reference").HasColumnType("TEXT").IsRequired();
            b.Property<Guid>("SaleId").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Reference");
            b.HasIndex("TenantId", "BranchId", "SaleId");
            b.ToTable("TrainingPaymentReferences");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Sales.TrainingPaymentReferenceRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Sales.TrainingSaleRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "SaleId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
