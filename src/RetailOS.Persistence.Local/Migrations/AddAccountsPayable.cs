using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130080000_AddAccountsPayable")]
public sealed class AddAccountsPayable : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierInvoices", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
            Reference = table.Column<string>(type: "TEXT", nullable: false),
            NormalizedReference = table.Column<string>(type: "TEXT", nullable: false),
            IssuedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            DueAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            Total = table.Column<decimal>(type: "TEXT", nullable: false),
            Paid = table.Column<decimal>(type: "TEXT", nullable: false),
            Status = table.Column<int>(type: "INTEGER", nullable: false),
            PurchaseOrderId = table.Column<Guid>(type: "TEXT", nullable: true),
            Version = table.Column<int>(type: "INTEGER", nullable: false),
            CreatedBy = table.Column<Guid>(type: "TEXT", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SupplierInvoices", x => new { x.TenantId, x.BranchId, x.Id });
            table.ForeignKey("FK_SupplierInvoices_Suppliers", x => new { x.TenantId, x.SupplierId },
                "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_SupplierInvoices_PurchaseOrders", x => new { x.TenantId, x.BranchId, x.PurchaseOrderId },
                "PurchaseOrders", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateTable("SupplierPayments", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            InvoiceId = table.Column<Guid>(type: "TEXT", nullable: false),
            Amount = table.Column<decimal>(type: "TEXT", nullable: false),
            PaidAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            Method = table.Column<string>(type: "TEXT", nullable: false),
            Reference = table.Column<string>(type: "TEXT", nullable: true),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SupplierPayments", x => new { x.TenantId, x.BranchId, x.Id });
            table.ForeignKey("FK_SupplierPayments_SupplierInvoices", x => new { x.TenantId, x.BranchId, x.InvoiceId },
                "SupplierInvoices", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierInvoices_TenantId_BranchId_SupplierId_NormalizedReference",
            "SupplierInvoices", new[] { "TenantId", "BranchId", "SupplierId", "NormalizedReference" }, unique: true);
        m.CreateIndex("IX_SupplierInvoices_TenantId_SupplierId",
            "SupplierInvoices", new[] { "TenantId", "SupplierId" });
        m.CreateIndex("IX_SupplierInvoices_TenantId_BranchId_PurchaseOrderId",
            "SupplierInvoices", new[] { "TenantId", "BranchId", "PurchaseOrderId" });
        m.CreateIndex("IX_SupplierPayments_TenantId_BranchId_InvoiceId_PaidAtUtc",
            "SupplierPayments", new[] { "TenantId", "BranchId", "InvoiceId", "PaidAtUtc" });
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("SupplierPayments");
        m.DropTable("SupplierInvoices");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => AccountsPayableMigrationModel.Build(modelBuilder);
}

internal static class AccountsPayableMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        AdvancedPurchasingTermsMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierInvoiceRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<string>("Reference").IsRequired().HasColumnType("TEXT");
            b.Property<string>("NormalizedReference").IsRequired().HasColumnType("TEXT");
            b.Property<DateTimeOffset>("IssuedAtUtc").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("DueAtUtc").HasColumnType("TEXT");
            b.Property<decimal>("Total").HasColumnType("TEXT");
            b.Property<decimal>("Paid").HasColumnType("TEXT");
            b.Property<int>("Status").HasColumnType("INTEGER");
            b.Property<Guid?>("PurchaseOrderId").HasColumnType("TEXT");
            b.Property<int>("Version").IsConcurrencyToken().HasColumnType("INTEGER");
            b.Property<Guid>("CreatedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "SupplierId", "NormalizedReference").IsUnique();
            b.HasIndex("TenantId", "SupplierId");
            b.HasIndex("TenantId", "BranchId", "PurchaseOrderId");
            b.ToTable("SupplierInvoices");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPaymentRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("InvoiceId").HasColumnType("TEXT");
            b.Property<decimal>("Amount").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("PaidAtUtc").HasColumnType("TEXT");
            b.Property<string>("Method").IsRequired().HasColumnType("TEXT");
            b.Property<string>("Reference").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "InvoiceId", "PaidAtUtc");
            b.ToTable("SupplierPayments");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierInvoiceRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseOrderRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "PurchaseOrderId").OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierPaymentRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierInvoiceRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "InvoiceId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
