using Microsoft.EntityFrameworkCore;
using RetailOS.Persistence.Local.Catalog;
using RetailOS.Persistence.Local.Inventory;
using RetailOS.Persistence.Local.Sales;

namespace RetailOS.Persistence.Local;

public sealed class LocalDbContext(DbContextOptions<LocalDbContext> options) : DbContext(options)
{
    internal DbSet<MovementRow> Movements => Set<MovementRow>();
    internal DbSet<OutboxRow> Outbox => Set<OutboxRow>();

    internal DbSet<CatalogDepartmentRow> CatalogDepartments => Set<CatalogDepartmentRow>();
    internal DbSet<CatalogProductRow> CatalogProducts => Set<CatalogProductRow>();
    internal DbSet<CatalogCodeRow> CatalogCodes => Set<CatalogCodeRow>();
    internal DbSet<CatalogHistoryRow> CatalogHistory => Set<CatalogHistoryRow>();

    internal DbSet<RetailOS.Persistence.Local.Pricing.PriceListRow> PriceLists => Set<RetailOS.Persistence.Local.Pricing.PriceListRow>();
    internal DbSet<RetailOS.Persistence.Local.Pricing.PriceRuleRow> PriceRules => Set<RetailOS.Persistence.Local.Pricing.PriceRuleRow>();
    internal DbSet<WarehouseRow> Warehouses => Set<WarehouseRow>();
    internal DbSet<SupplierRow> Suppliers => Set<SupplierRow>();
    internal DbSet<PurchaseOrderRow> PurchaseOrders => Set<PurchaseOrderRow>();
    internal DbSet<PurchaseOrderLineRow> PurchaseOrderLines => Set<PurchaseOrderLineRow>();
    internal DbSet<InventoryBalanceRow> InventoryBalances => Set<InventoryBalanceRow>();
    internal DbSet<StockLedgerRow> StockLedger => Set<StockLedgerRow>();
    internal DbSet<PurchaseReceiptRow> PurchaseReceipts => Set<PurchaseReceiptRow>();
    internal DbSet<PurchaseReceiptLineRow> PurchaseReceiptLines => Set<PurchaseReceiptLineRow>();
    internal DbSet<SupplierProductTermsRow> SupplierProductTerms => Set<SupplierProductTermsRow>();
    internal DbSet<SupplierCostHistoryRow> SupplierCostHistory => Set<SupplierCostHistoryRow>();
    internal DbSet<SupplierInvoiceRow> SupplierInvoices => Set<SupplierInvoiceRow>();
    internal DbSet<SupplierPaymentRow> SupplierPayments => Set<SupplierPaymentRow>();
    internal DbSet<SupplierReturnRow> SupplierReturns => Set<SupplierReturnRow>();

    internal DbSet<CashShiftRow> CashShifts => Set<CashShiftRow>();
    internal DbSet<DrawerMovementRow> DrawerMovements => Set<DrawerMovementRow>();

    internal DbSet<TrainingSaleRow> TrainingSales => Set<TrainingSaleRow>();
    internal DbSet<SaleEventRow> SaleEvents => Set<SaleEventRow>();

    internal DbSet<TrainingRefundRow> TrainingRefunds => Set<TrainingRefundRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => ConfigureModel(modelBuilder);

    internal static void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "11.0.0");
        modelBuilder.Entity<MovementRow>(b =>
        {
            b.ToTable("InventoryMovements");
            b.HasKey(x => new { x.TenantId, x.BranchId, x.MovementId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.MovementId).HasColumnType("TEXT");
            b.Property(x => x.DeviceId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.Quantity).HasColumnType("TEXT");
            b.Property(x => x.OccurredAtUtc).HasColumnType("TEXT");
        });
        modelBuilder.Entity<OutboxRow>(b =>
        {
            b.ToTable("Outbox");
            b.HasKey(x => x.Sequence);
            b.Property(x => x.Sequence).ValueGeneratedOnAdd().HasColumnType("INTEGER");
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.MovementId).HasColumnType("TEXT");
            b.Property(x => x.DeviceId).HasColumnType("TEXT");
            b.Property(x => x.Kind).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.Payload).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.OccurredAtUtc).HasColumnType("TEXT");
            b.Property(x => x.Acknowledged).HasColumnType("INTEGER");
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.MovementId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Acknowledged, x.Sequence });
            b.HasOne<MovementRow>().WithOne().HasForeignKey<OutboxRow>(x => new { x.TenantId, x.BranchId, x.MovementId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<RetailOS.Persistence.Local.Plugins.IndustrySelectionRow>(b =>
        {
            b.ToTable("IndustrySelections");
            b.HasKey(x => new { x.TenantId, x.BranchId });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.ModuleIdsJson).IsRequired().HasColumnType("TEXT");
        });
        CatalogModel.Configure(modelBuilder);
        Pricing.PriceModel.Configure(modelBuilder);
        InventoryModel.Configure(modelBuilder);
        CashShiftModel.Configure(modelBuilder);
        TrainingSaleModel.Configure(modelBuilder);
        TrainingRefundModel.Configure(modelBuilder);
    }
}

internal sealed class MovementRow
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid MovementId { get; set; }
    public Guid DeviceId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

internal sealed class OutboxRow
{
    public long Sequence { get; set; }
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid MovementId { get; set; }
    public Guid DeviceId { get; set; }
    public string Kind { get; set; } = "";
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAtUtc { get; set; }
    public bool Acknowledged { get; set; }
}
