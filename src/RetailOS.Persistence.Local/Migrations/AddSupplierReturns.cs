using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130090000_AddSupplierReturns")]
public sealed class AddSupplierReturns : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierReturns", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductVersion = table.Column<int>(type: "INTEGER", nullable: false),
            PurchaseReceiptId = table.Column<Guid>(type: "TEXT", nullable: false),
            Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
            Reason = table.Column<string>(type: "TEXT", nullable: false),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            OccurredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SupplierReturns", x => new { x.TenantId, x.BranchId, x.Id });
            table.ForeignKey("FK_SupplierReturns_Suppliers", x => new { x.TenantId, x.SupplierId },
                "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_SupplierReturns_CatalogProducts", x => new { x.TenantId, x.ProductId },
                "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_SupplierReturns_PurchaseReceipts", x => new { x.TenantId, x.BranchId, x.PurchaseReceiptId },
                "PurchaseReceipts", new[] { "TenantId", "BranchId", "ReceiptId" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierReturns_TenantId_SupplierId", "SupplierReturns", new[] { "TenantId", "SupplierId" });
        m.CreateIndex("IX_SupplierReturns_TenantId_ProductId", "SupplierReturns", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_SupplierReturns_ReceiptProduct", "SupplierReturns",
            new[] { "TenantId", "BranchId", "PurchaseReceiptId", "ProductId" });
        m.CreateIndex("IX_SupplierReturns_ProductTime", "SupplierReturns",
            new[] { "TenantId", "BranchId", "ProductId", "OccurredAtUtc" });
    }

    protected override void Down(MigrationBuilder m) => m.DropTable("SupplierReturns");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierReturnsMigrationModel.Build(modelBuilder);
}

internal static class SupplierReturnsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        AccountsPayableMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierReturnRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("ProductVersion").HasColumnType("INTEGER");
            b.Property<Guid>("PurchaseReceiptId").HasColumnType("TEXT");
            b.Property<decimal>("Quantity").HasColumnType("TEXT");
            b.Property<string>("Reason").IsRequired().HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("OccurredAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "SupplierId");
            b.HasIndex("TenantId", "ProductId");
            b.HasIndex("TenantId", "BranchId", "PurchaseReceiptId", "ProductId");
            b.HasIndex("TenantId", "BranchId", "ProductId", "OccurredAtUtc");
            b.ToTable("SupplierReturns");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierReturnRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseReceiptRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "PurchaseReceiptId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
