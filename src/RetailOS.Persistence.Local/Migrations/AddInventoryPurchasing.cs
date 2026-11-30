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
        m.CreateIndex("IX_PurchaseOrders_TenantId_SupplierId", "PurchaseOrders", new[] { "TenantId", "SupplierId" });
        m.CreateIndex("IX_PurchaseOrderLines_TenantId_ProductId", "PurchaseOrderLines", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_InventoryBalances_TenantId_ProductId", "InventoryBalances", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_StockLedger_TenantId_ProductId", "StockLedger", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_PurchaseReceiptLines_TenantId_BranchId_OrderId_OrderLineId", "PurchaseReceiptLines", new[] { "TenantId", "BranchId", "OrderId", "OrderLineId" });
        m.CreateIndex("IX_PurchaseReceiptLines_TenantId_BranchId_MovementId", "PurchaseReceiptLines", new[] { "TenantId", "BranchId", "MovementId" });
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
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.WarehouseRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<string>("Name").IsRequired().HasColumnType("TEXT");
            b.Property<string>("NormalizedName").IsRequired().HasColumnType("TEXT");
            b.Property<bool>("IsDefault").HasColumnType("INTEGER");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "NormalizedName").IsUnique();
            b.HasIndex("TenantId", "BranchId", "IsDefault").IsUnique().HasFilter("IsDefault = 1");
            b.ToTable("InventoryWarehouses");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<string>("Name").IsRequired().HasColumnType("TEXT");
            b.Property<string>("NormalizedName").IsRequired().HasColumnType("TEXT");
            b.Property<string>("TaxId").HasColumnType("TEXT");
            b.Property<string>("Phone").HasColumnType("TEXT");
            b.Property<string>("Email").HasColumnType("TEXT");
            b.Property<bool>("Active").HasColumnType("INTEGER");
            b.Property<Guid>("CreatedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "Id");
            b.HasIndex("TenantId", "NormalizedName").IsUnique();
            b.ToTable("Suppliers");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseOrderRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<string>("Number").IsRequired().HasColumnType("TEXT");
            b.Property<int>("Status").HasColumnType("INTEGER");
            b.Property<Guid>("CreatedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "Number").IsUnique();
            b.HasIndex("TenantId", "BranchId", "SupplierId");
            b.HasIndex("TenantId", "SupplierId");
            b.ToTable("PurchaseOrders");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseOrderLineRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("OrderId").HasColumnType("TEXT");
            b.Property<Guid>("LineId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("ProductVersion").HasColumnType("INTEGER");
            b.Property<string>("PurchaseUnitSymbol").IsRequired().HasColumnType("TEXT");
            b.Property<decimal>("PurchaseFactorToStock").HasColumnType("TEXT");
            b.Property<decimal>("OrderedQuantity").HasColumnType("TEXT");
            b.Property<decimal>("ReceivedQuantity").HasColumnType("TEXT");
            b.Property<decimal>("UnitCostPerPurchaseUnit").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "OrderId", "LineId");
            b.HasIndex("TenantId", "BranchId", "ProductId");
            b.HasIndex("TenantId", "ProductId");
            b.ToTable("PurchaseOrderLines");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.InventoryBalanceRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("WarehouseId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<decimal>("Quantity").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            b.Property<int>("Version").IsConcurrencyToken().HasColumnType("INTEGER");
            b.HasKey("TenantId", "BranchId", "WarehouseId", "ProductId");
            b.HasIndex("TenantId", "ProductId");
            b.ToTable("InventoryBalances");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.StockLedgerRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("MovementId").HasColumnType("TEXT");
            b.Property<Guid>("WarehouseId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("Kind").HasColumnType("INTEGER");
            b.Property<decimal>("QuantityDelta").HasColumnType("TEXT");
            b.Property<decimal?>("CostPerStockUnit").HasColumnType("TEXT");
            b.Property<Guid?>("ReferenceId").HasColumnType("TEXT");
            b.Property<string>("Reason").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("OccurredAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "MovementId");
            b.HasIndex("TenantId", "BranchId", "WarehouseId", "ProductId", "OccurredAtUtc");
            b.HasIndex("TenantId", "ProductId");
            b.ToTable("StockLedger");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseReceiptRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("ReceiptId").HasColumnType("TEXT");
            b.Property<Guid>("OrderId").HasColumnType("TEXT");
            b.Property<string>("PayloadHash").IsRequired().HasColumnType("TEXT");
            b.Property<Guid>("CreatedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "ReceiptId");
            b.HasIndex("TenantId", "BranchId", "OrderId");
            b.ToTable("PurchaseReceipts");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseReceiptLineRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("ReceiptId").HasColumnType("TEXT");
            b.Property<Guid>("LineId").HasColumnType("TEXT");
            b.Property<Guid>("OrderId").HasColumnType("TEXT");
            b.Property<Guid>("OrderLineId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<decimal>("PurchaseQuantity").HasColumnType("TEXT");
            b.Property<decimal>("StockQuantity").HasColumnType("TEXT");
            b.Property<decimal>("UnitCostPerStockUnit").HasColumnType("TEXT");
            b.Property<Guid>("MovementId").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "ReceiptId", "LineId");
            b.HasIndex("TenantId", "BranchId", "OrderId", "OrderLineId");
            b.HasIndex("TenantId", "BranchId", "MovementId");
            b.ToTable("PurchaseReceiptLines");
        });

        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseOrderRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseOrderLineRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseOrderRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "OrderId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.InventoryBalanceRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.WarehouseRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "WarehouseId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.StockLedgerRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.WarehouseRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "WarehouseId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseReceiptRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseOrderRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "OrderId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseReceiptLineRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseReceiptRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "ReceiptId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.PurchaseOrderLineRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "OrderId", "OrderLineId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.StockLedgerRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "MovementId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
