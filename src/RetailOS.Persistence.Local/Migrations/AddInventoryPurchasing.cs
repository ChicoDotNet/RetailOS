using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RetailOS.Persistence.Local.Inventory;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129030000_AddInventoryPurchasing")]
public sealed class AddInventoryPurchasing : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("InventoryWarehouses", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            Name = table.Column<string>(type: "TEXT", nullable: false),
            NormalizedName = table.Column<string>(type: "TEXT", nullable: false),
            IsDefault = table.Column<bool>(type: "INTEGER", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_InventoryWarehouses", x => new { x.TenantId, x.BranchId, x.Id }));

        m.CreateTable("Suppliers", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            Name = table.Column<string>(type: "TEXT", nullable: false),
            NormalizedName = table.Column<string>(type: "TEXT", nullable: false),
            TaxId = table.Column<string>(type: "TEXT", nullable: true),
            Phone = table.Column<string>(type: "TEXT", nullable: true),
            Email = table.Column<string>(type: "TEXT", nullable: true),
            Active = table.Column<bool>(type: "INTEGER", nullable: false),
            CreatedBy = table.Column<Guid>(type: "TEXT", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_Suppliers", x => new { x.TenantId, x.Id }));

        m.CreateTable("PurchaseOrders", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            Id = table.Column<Guid>(type: "TEXT", nullable: false),
            SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
            Number = table.Column<string>(type: "TEXT", nullable: false),
            Status = table.Column<int>(type: "INTEGER", nullable: false),
            CreatedBy = table.Column<Guid>(type: "TEXT", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_PurchaseOrders", x => new { x.TenantId, x.BranchId, x.Id });
            table.ForeignKey("FK_PurchaseOrders_Suppliers_TenantId_SupplierId", x => new { x.TenantId, x.SupplierId }, "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("PurchaseOrderLines", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            OrderId = table.Column<Guid>(type: "TEXT", nullable: false),
            LineId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductVersion = table.Column<int>(type: "INTEGER", nullable: false),
            PurchaseUnitSymbol = table.Column<string>(type: "TEXT", nullable: false),
            PurchaseFactorToStock = table.Column<decimal>(type: "TEXT", nullable: false),
            OrderedQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
            ReceivedQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
            UnitCostPerPurchaseUnit = table.Column<decimal>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_PurchaseOrderLines", x => new { x.TenantId, x.BranchId, x.OrderId, x.LineId });
            table.ForeignKey("FK_PurchaseOrderLines_PurchaseOrders_TenantId_BranchId_OrderId", x => new { x.TenantId, x.BranchId, x.OrderId }, "PurchaseOrders", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_PurchaseOrderLines_CatalogProducts_TenantId_ProductId", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("InventoryBalances", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            WarehouseId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
            Version = table.Column<int>(type: "INTEGER", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_InventoryBalances", x => new { x.TenantId, x.BranchId, x.WarehouseId, x.ProductId });
            table.ForeignKey("FK_InventoryBalances_InventoryWarehouses_TenantId_BranchId_WarehouseId", x => new { x.TenantId, x.BranchId, x.WarehouseId }, "InventoryWarehouses", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_InventoryBalances_CatalogProducts_TenantId_ProductId", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("StockLedger", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            MovementId = table.Column<Guid>(type: "TEXT", nullable: false),
            WarehouseId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            Kind = table.Column<int>(type: "INTEGER", nullable: false),
            QuantityDelta = table.Column<decimal>(type: "TEXT", nullable: false),
            CostPerStockUnit = table.Column<decimal>(type: "TEXT", nullable: true),
            ReferenceId = table.Column<Guid>(type: "TEXT", nullable: true),
            Reason = table.Column<string>(type: "TEXT", nullable: true),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            OccurredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_StockLedger", x => new { x.TenantId, x.BranchId, x.MovementId });
            table.ForeignKey("FK_StockLedger_InventoryWarehouses_TenantId_BranchId_WarehouseId", x => new { x.TenantId, x.BranchId, x.WarehouseId }, "InventoryWarehouses", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_StockLedger_CatalogProducts_TenantId_ProductId", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("PurchaseReceipts", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            ReceiptId = table.Column<Guid>(type: "TEXT", nullable: false),
            OrderId = table.Column<Guid>(type: "TEXT", nullable: false),
            PayloadHash = table.Column<string>(type: "TEXT", nullable: false),
            CreatedBy = table.Column<Guid>(type: "TEXT", nullable: false),
            CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_PurchaseReceipts", x => new { x.TenantId, x.BranchId, x.ReceiptId });
            table.ForeignKey("FK_PurchaseReceipts_PurchaseOrders_TenantId_BranchId_OrderId", x => new { x.TenantId, x.BranchId, x.OrderId }, "PurchaseOrders", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });

        m.CreateTable("PurchaseReceiptLines", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
            ReceiptId = table.Column<Guid>(type: "TEXT", nullable: false),
            LineId = table.Column<Guid>(type: "TEXT", nullable: false),
            OrderId = table.Column<Guid>(type: "TEXT", nullable: false),
            OrderLineId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            PurchaseQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
            StockQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
            UnitCostPerStockUnit = table.Column<decimal>(type: "TEXT", nullable: false),
            MovementId = table.Column<Guid>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_PurchaseReceiptLines", x => new { x.TenantId, x.BranchId, x.ReceiptId, x.LineId });
            table.ForeignKey("FK_PurchaseReceiptLines_PurchaseReceipts_TenantId_BranchId_ReceiptId", x => new { x.TenantId, x.BranchId, x.ReceiptId }, "PurchaseReceipts", new[] { "TenantId", "BranchId", "ReceiptId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_PurchaseReceiptLines_PurchaseOrderLines_TenantId_BranchId_OrderId_OrderLineId", x => new { x.TenantId, x.BranchId, x.OrderId, x.OrderLineId }, "PurchaseOrderLines", new[] { "TenantId", "BranchId", "OrderId", "LineId" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_PurchaseReceiptLines_StockLedger_TenantId_BranchId_MovementId", x => new { x.TenantId, x.BranchId, x.MovementId }, "StockLedger", new[] { "TenantId", "BranchId", "MovementId" }, onDelete: ReferentialAction.Restrict);
        });

        m.CreateIndex("IX_InventoryWarehouses_TenantId_BranchId_NormalizedName", "InventoryWarehouses", new[] { "TenantId", "BranchId", "NormalizedName" }, unique: true);
        m.CreateIndex("IX_InventoryWarehouses_TenantId_BranchId_IsDefault", "InventoryWarehouses", new[] { "TenantId", "BranchId", "IsDefault" }, unique: true, filter: "IsDefault = 1");
        m.CreateIndex("IX_Suppliers_TenantId_NormalizedName", "Suppliers", new[] { "TenantId", "NormalizedName" }, unique: true);
        m.CreateIndex("IX_PurchaseOrders_TenantId_BranchId_Number", "PurchaseOrders", new[] { "TenantId", "BranchId", "Number" }, unique: true);
        m.CreateIndex("IX_PurchaseOrders_TenantId_BranchId_SupplierId", "PurchaseOrders", new[] { "TenantId", "BranchId", "SupplierId" });
        m.CreateIndex("IX_PurchaseOrderLines_TenantId_BranchId_ProductId", "PurchaseOrderLines", new[] { "TenantId", "BranchId", "ProductId" });
        m.CreateIndex("IX_StockLedger_TenantId_BranchId_WarehouseId_ProductId_OccurredAtUtc", "StockLedger", new[] { "TenantId", "BranchId", "WarehouseId", "ProductId", "OccurredAtUtc" });
        m.CreateIndex("IX_PurchaseReceipts_TenantId_BranchId_OrderId", "PurchaseReceipts", new[] { "TenantId", "BranchId", "OrderId" });
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("PurchaseReceiptLines");
        m.DropTable("PurchaseReceipts");
        m.DropTable("StockLedger");
        m.DropTable("InventoryBalances");
        m.DropTable("PurchaseOrderLines");
        m.DropTable("PurchaseOrders");
        m.DropTable("Suppliers");
        m.DropTable("InventoryWarehouses");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => InventoryMigrationModel.Build(modelBuilder);
}

internal static class InventoryMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        PriceMigrationModel.Build(modelBuilder);
        InventoryModel.Configure(modelBuilder);
    }
}
