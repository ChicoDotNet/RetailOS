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
        m.CreateTable("SupplierReturns", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false),
            BranchId = t.Column<Guid>("TEXT", nullable: false),
            Id = t.Column<Guid>("TEXT", nullable: false),
            ReceiptId = t.Column<Guid>("TEXT", nullable: false),
            ReceiptLineId = t.Column<Guid>("TEXT", nullable: false),
            OrderId = t.Column<Guid>("TEXT", nullable: false),
            OrderLineId = t.Column<Guid>("TEXT", nullable: false),
            ProductId = t.Column<Guid>("TEXT", nullable: false),
            Quantity = t.Column<decimal>("TEXT", nullable: false),
            PurchaseUnit = t.Column<string>("TEXT", nullable: false),
            StockQuantity = t.Column<decimal>("TEXT", nullable: false),
            UnitCostPerPurchaseUnit = t.Column<decimal>("TEXT", nullable: false),
            NetAmount = t.Column<decimal>("TEXT", nullable: false),
            Reason = t.Column<string>("TEXT", nullable: false),
            ActorId = t.Column<Guid>("TEXT", nullable: false),
            RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false),
            MovementId = t.Column<Guid>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_SupplierReturns", x => new { x.TenantId, x.BranchId, x.Id });
            t.ForeignKey("FK_SupplierReturns_PurchaseReceiptLines", x => new { x.TenantId, x.BranchId, x.ReceiptId, x.ReceiptLineId },
                "PurchaseReceiptLines", new[] { "TenantId", "BranchId", "ReceiptId", "LineId" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_SupplierReturns_StockLedger", x => new { x.TenantId, x.BranchId, x.MovementId },
                "StockLedger", new[] { "TenantId", "BranchId", "MovementId" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierReturns_TenantId_BranchId_ReceiptId_ReceiptLineId", "SupplierReturns", new[] { "TenantId", "BranchId", "ReceiptId", "ReceiptLineId" });
        m.CreateIndex("IX_SupplierReturns_TenantId_BranchId_MovementId", "SupplierReturns", new[] { "TenantId", "BranchId", "MovementId" }, unique: true);
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("SupplierReturns");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierReturnsMigrationModel.Build(modelBuilder);
}
internal static class SupplierReturnsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        RequestOffersMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierReturnRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("ReceiptId").HasColumnType("TEXT");
            b.Property<Guid>("ReceiptLineId").HasColumnType("TEXT");
            b.Property<Guid>("OrderId").HasColumnType("TEXT");
            b.Property<Guid>("OrderLineId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<decimal>("Quantity").HasColumnType("TEXT");
            b.Property<string>("PurchaseUnit").IsRequired().HasColumnType("TEXT");
            b.Property<decimal>("StockQuantity").HasColumnType("TEXT");
            b.Property<decimal>("UnitCostPerPurchaseUnit").HasColumnType("TEXT");
            b.Property<decimal>("NetAmount").HasColumnType("TEXT");
            b.Property<string>("Reason").IsRequired().HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.Property<Guid>("MovementId").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "ReceiptId", "ReceiptLineId");
            b.HasIndex("TenantId", "BranchId", "MovementId").IsUnique();
            b.ToTable("SupplierReturns");
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseReceiptLineRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "ReceiptId", "ReceiptLineId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.StockLedgerRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "MovementId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
