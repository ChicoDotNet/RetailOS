using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130070000_AddSupplierProductTerms")]
public sealed class AddSupplierProductTerms : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierProductTerms", table => new
        {
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductVersion = table.Column<int>(type: "INTEGER", nullable: false),
            SupplierSku = table.Column<string>(type: "TEXT", nullable: true),
            UnitCostPerPurchaseUnit = table.Column<decimal>(type: "TEXT", nullable: false),
            MinimumOrderQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
            LeadTimeDays = table.Column<int>(type: "INTEGER", nullable: false),
            Preferred = table.Column<bool>(type: "INTEGER", nullable: false),
            Active = table.Column<bool>(type: "INTEGER", nullable: false),
            Version = table.Column<int>(type: "INTEGER", nullable: false),
            UpdatedBy = table.Column<Guid>(type: "TEXT", nullable: false),
            UpdatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SupplierProductTerms", x => new { x.TenantId, x.SupplierId, x.ProductId });
            table.ForeignKey("FK_SupplierProductTerms_Suppliers", x => new { x.TenantId, x.SupplierId }, "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_SupplierProductTerms_CatalogProducts", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateTable("SupplierCostHistory", table => new
        {
            Sequence = table.Column<long>(type: "INTEGER", nullable: false).Annotation("Sqlite:Autoincrement", true),
            TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
            SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
            ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
            TermsVersion = table.Column<int>(type: "INTEGER", nullable: false),
            UnitCostPerPurchaseUnit = table.Column<decimal>(type: "TEXT", nullable: false),
            MinimumOrderQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
            LeadTimeDays = table.Column<int>(type: "INTEGER", nullable: false),
            Preferred = table.Column<bool>(type: "INTEGER", nullable: false),
            ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
            ChangedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_SupplierCostHistory", x => x.Sequence);
            table.ForeignKey("FK_SupplierCostHistory_Suppliers", x => new { x.TenantId, x.SupplierId }, "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_SupplierCostHistory_CatalogProducts", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierProductTerms_TenantId_ProductId", "SupplierProductTerms",
            new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_SupplierProductTerms_ProductPreferred", "SupplierProductTerms",
            new[] { "TenantId", "ProductId", "Preferred" }, unique: true, filter: "Preferred = 1 AND Active = 1");
        m.CreateIndex("IX_SupplierCostHistory_TenantId_ProductId", "SupplierCostHistory",
            new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_SupplierCostHistory_RelationTime", "SupplierCostHistory",
            new[] { "TenantId", "SupplierId", "ProductId", "ChangedAtUtc" });
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("SupplierCostHistory");
        m.DropTable("SupplierProductTerms");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => AdvancedPurchasingTermsMigrationModel.Build(modelBuilder);
}

internal static class AdvancedPurchasingTermsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        MasterAssociationMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierProductTermsRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("ProductVersion").HasColumnType("INTEGER");
            b.Property<string>("SupplierSku").HasColumnType("TEXT");
            b.Property<decimal>("UnitCostPerPurchaseUnit").HasColumnType("TEXT");
            b.Property<decimal>("MinimumOrderQuantity").HasColumnType("TEXT");
            b.Property<int>("LeadTimeDays").HasColumnType("INTEGER");
            b.Property<bool>("Preferred").HasColumnType("INTEGER");
            b.Property<bool>("Active").HasColumnType("INTEGER");
            b.Property<int>("Version").IsConcurrencyToken().HasColumnType("INTEGER");
            b.Property<Guid>("UpdatedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "SupplierId", "ProductId");
            b.HasIndex("TenantId", "ProductId");
            b.HasIndex("TenantId", "ProductId", "Preferred").IsUnique().HasFilter("Preferred = 1 AND Active = 1");
            b.ToTable("SupplierProductTerms");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierCostHistoryRow", b =>
        {
            b.Property<long>("Sequence").ValueGeneratedOnAdd().HasColumnType("INTEGER");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("TermsVersion").HasColumnType("INTEGER");
            b.Property<decimal>("UnitCostPerPurchaseUnit").HasColumnType("TEXT");
            b.Property<decimal>("MinimumOrderQuantity").HasColumnType("TEXT");
            b.Property<int>("LeadTimeDays").HasColumnType("INTEGER");
            b.Property<bool>("Preferred").HasColumnType("INTEGER");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("ChangedAtUtc").HasColumnType("TEXT");
            b.HasKey("Sequence");
            b.HasIndex("TenantId", "ProductId");
            b.HasIndex("TenantId", "SupplierId", "ProductId", "ChangedAtUtc");
            b.ToTable("SupplierCostHistory");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierProductTermsRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierCostHistoryRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
