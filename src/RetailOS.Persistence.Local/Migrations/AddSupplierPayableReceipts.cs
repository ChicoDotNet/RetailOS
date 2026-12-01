using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261201090000_AddSupplierPayableReceipts")]
public sealed class AddSupplierPayableReceipts : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierPayableReceipts", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false),
            BranchId = t.Column<Guid>("TEXT", nullable: false),
            ReceiptId = t.Column<Guid>("TEXT", nullable: false),
            PayableId = t.Column<Guid>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_SupplierPayableReceipts", x => new { x.TenantId, x.BranchId, x.ReceiptId });
            t.ForeignKey("FK_SupplierPayableReceipts_SupplierPayables", x => new { x.TenantId, x.BranchId, x.PayableId },
                "SupplierPayables", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_SupplierPayableReceipts_PurchaseReceipts", x => new { x.TenantId, x.BranchId, x.ReceiptId },
                "PurchaseReceipts", new[] { "TenantId", "BranchId", "ReceiptId" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierPayableReceipts_TenantId_BranchId_PayableId", "SupplierPayableReceipts",
            new[] { "TenantId", "BranchId", "PayableId" });
        m.Sql("INSERT INTO SupplierPayableReceipts (TenantId, BranchId, ReceiptId, PayableId) SELECT TenantId, BranchId, ReceiptId, Id FROM SupplierPayables");
    }
    protected override void Down(MigrationBuilder m)
    {
        // Downgrade is unsafe if multi-receipt invoices exist; fail instead of losing reconciliation history.
        m.Sql("CREATE TEMP TABLE RetailOS_PayableDowngradeGuard (Count INTEGER CHECK (Count = 0))");
        m.Sql("INSERT INTO RetailOS_PayableDowngradeGuard SELECT COUNT(*) FROM (SELECT TenantId, BranchId, PayableId FROM SupplierPayableReceipts GROUP BY TenantId, BranchId, PayableId HAVING COUNT(*) > 1)");
        m.Sql("DROP TABLE RetailOS_PayableDowngradeGuard");
        m.DropTable("SupplierPayableReceipts");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierPayableReceiptsMigrationModel.Build(modelBuilder);
}
internal static class SupplierPayableReceiptsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        SupplierCreditsMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPayableReceiptRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("ReceiptId").HasColumnType("TEXT");
            b.Property<Guid>("PayableId").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "ReceiptId");
            b.HasIndex("TenantId", "BranchId", "PayableId");
            b.ToTable("SupplierPayableReceipts");
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierPayableRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "PayableId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseReceiptRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "ReceiptId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
