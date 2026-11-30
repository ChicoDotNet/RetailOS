using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130081000_AddSupplierPayables")]
public sealed class AddSupplierPayables : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierPayables", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false), BranchId = t.Column<Guid>("TEXT", nullable: false),
            Id = t.Column<Guid>("TEXT", nullable: false), ReceiptId = t.Column<Guid>("TEXT", nullable: false),
            SupplierId = t.Column<Guid>("TEXT", nullable: false), Reference = t.Column<string>("TEXT", nullable: false),
            IssueDate = t.Column<DateOnly>("TEXT", nullable: false), DueDate = t.Column<DateOnly>("TEXT", nullable: false),
            NetAmount = t.Column<decimal>("TEXT", nullable: false), RecordedBy = t.Column<Guid>("TEXT", nullable: false),
            RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_SupplierPayables", x => new { x.TenantId, x.BranchId, x.Id });
            t.ForeignKey("FK_SupplierPayables_PurchaseReceipts", x => new { x.TenantId, x.BranchId, x.ReceiptId },
                "PurchaseReceipts", new[] { "TenantId", "BranchId", "ReceiptId" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_SupplierPayables_Suppliers", x => new { x.TenantId, x.SupplierId },
                "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierPayables_TenantId_BranchId_ReceiptId", "SupplierPayables", new[] { "TenantId", "BranchId", "ReceiptId" }, unique: true);
        m.CreateIndex("IX_SupplierPayables_TenantId_SupplierId_Reference", "SupplierPayables", new[] { "TenantId", "SupplierId", "Reference" }, unique: true);
        m.CreateIndex("IX_SupplierPayables_TenantId_SupplierId", "SupplierPayables", new[] { "TenantId", "SupplierId" });
        m.CreateTable("SupplierPayments", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false), BranchId = t.Column<Guid>("TEXT", nullable: false),
            Id = t.Column<Guid>("TEXT", nullable: false), PayableId = t.Column<Guid>("TEXT", nullable: false),
            Amount = t.Column<decimal>("TEXT", nullable: false), PaidOn = t.Column<DateOnly>("TEXT", nullable: false),
            Method = t.Column<string>("TEXT", nullable: false), Reference = t.Column<string>("TEXT", nullable: false),
            RecordedBy = t.Column<Guid>("TEXT", nullable: false), RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_SupplierPayments", x => new { x.TenantId, x.BranchId, x.Id });
            t.ForeignKey("FK_SupplierPayments_SupplierPayables", x => new { x.TenantId, x.BranchId, x.PayableId },
                "SupplierPayables", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierPayments_TenantId_BranchId_PayableId", "SupplierPayments", new[] { "TenantId", "BranchId", "PayableId" });
        m.CreateIndex("IX_SupplierPayments_TenantId_BranchId_PayableId_Reference", "SupplierPayments", new[] { "TenantId", "BranchId", "PayableId", "Reference" }, unique: true);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("SupplierPayments");
        m.DropTable("SupplierPayables");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierPayablesMigrationModel.Build(modelBuilder);
}

internal static class SupplierPayablesMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        PurchaseOrderLifecycleMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPayableRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT"); b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT"); b.Property<Guid>("ReceiptId").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT"); b.Property<string>("Reference").IsRequired().HasColumnType("TEXT");
            b.Property<DateOnly>("IssueDate").HasColumnType("TEXT"); b.Property<DateOnly>("DueDate").HasColumnType("TEXT");
            b.Property<decimal>("NetAmount").HasColumnType("TEXT"); b.Property<Guid>("RecordedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id"); b.HasIndex("TenantId", "BranchId", "ReceiptId").IsUnique();
            b.HasIndex("TenantId", "SupplierId", "Reference").IsUnique(); b.HasIndex("TenantId", "SupplierId");
            b.ToTable("SupplierPayables");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPaymentRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT"); b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT"); b.Property<Guid>("PayableId").HasColumnType("TEXT");
            b.Property<decimal>("Amount").HasColumnType("TEXT"); b.Property<DateOnly>("PaidOn").HasColumnType("TEXT");
            b.Property<string>("Method").IsRequired().HasColumnType("TEXT"); b.Property<string>("Reference").IsRequired().HasColumnType("TEXT");
            b.Property<Guid>("RecordedBy").HasColumnType("TEXT"); b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id"); b.HasIndex("TenantId", "BranchId", "PayableId");
            b.HasIndex("TenantId", "BranchId", "PayableId", "Reference").IsUnique();
            b.ToTable("SupplierPayments");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPayableRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseReceiptRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "ReceiptId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPaymentRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierPayableRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "PayableId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
