using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129010000_AddCatalog")]
public sealed class AddCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CatalogDepartments",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                NormalizedName = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogDepartments", x => new { x.TenantId, x.Id });

            });
        migrationBuilder.CreateIndex("IX_CatalogDepartments_TenantId_NormalizedName", "CatalogDepartments", new[] { "TenantId", "NormalizedName" }, unique: true);
        migrationBuilder.CreateTable(
            name: "CatalogProducts",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                DepartmentId = table.Column<Guid>(type: "TEXT", nullable: false),
                Sku = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                NameSearch = table.Column<string>(type: "TEXT", nullable: false),
                Kind = table.Column<int>(type: "INTEGER", nullable: false),
                Dimension = table.Column<int>(type: "INTEGER", nullable: false),
                StockSymbol = table.Column<string>(type: "TEXT", nullable: false),
                StockFactor = table.Column<decimal>(type: "TEXT", nullable: false),
                PurchaseSymbol = table.Column<string>(type: "TEXT", nullable: false),
                PurchaseFactor = table.Column<decimal>(type: "TEXT", nullable: false),
                SaleSymbol = table.Column<string>(type: "TEXT", nullable: false),
                SaleFactor = table.Column<decimal>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                Active = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogProducts", x => new { x.TenantId, x.Id });
                table.ForeignKey("FK_CatalogProducts_CatalogDepartments_TenantId_DepartmentId", x => new { x.TenantId, x.DepartmentId }, "CatalogDepartments", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_CatalogProducts_TenantId_DepartmentId", "CatalogProducts", new[] { "TenantId", "DepartmentId" });
        migrationBuilder.CreateIndex("IX_CatalogProducts_TenantId_NameSearch", "CatalogProducts", new[] { "TenantId", "NameSearch" });
        migrationBuilder.CreateTable(
            name: "CatalogCodes",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                IsBarcode = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogCodes", x => new { x.TenantId, x.Code });
                table.ForeignKey("FK_CatalogCodes_CatalogProducts_TenantId_ProductId", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_CatalogCodes_TenantId_ProductId", "CatalogCodes", new[] { "TenantId", "ProductId" });
        migrationBuilder.CreateTable(
            name: "CatalogHistory",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
                AtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                Snapshot = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogHistory", x => new { x.TenantId, x.ProductId, x.Version });
                table.ForeignKey("FK_CatalogHistory_CatalogProducts_TenantId_ProductId", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });

    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("CatalogHistory");
        migrationBuilder.DropTable("CatalogCodes");
        migrationBuilder.DropTable("CatalogProducts");
        migrationBuilder.DropTable("CatalogDepartments");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => CatalogMigrationModel.Build(modelBuilder);
}

// Frozen I07 migration model; do not change after accepting this migration.
internal static class CatalogMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        InitialLocalModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Catalog.CatalogDepartmentRow", b =>
        {
            b.ToTable("CatalogDepartments");
            b.HasKey("TenantId", "Id");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<string>("Name").HasColumnType("TEXT").IsRequired();
            b.Property<string>("NormalizedName").HasColumnType("TEXT").IsRequired();
            b.HasIndex("TenantId", "NormalizedName").IsUnique();

        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Catalog.CatalogProductRow", b =>
        {
            b.ToTable("CatalogProducts");
            b.HasKey("TenantId", "Id");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("DepartmentId").HasColumnType("TEXT");
            b.Property<string>("Sku").HasColumnType("TEXT").IsRequired();
            b.Property<string>("Name").HasColumnType("TEXT").IsRequired();
            b.Property<string>("NameSearch").HasColumnType("TEXT").IsRequired();
            b.Property<int>("Kind").HasColumnType("INTEGER");
            b.Property<int>("Dimension").HasColumnType("INTEGER");
            b.Property<string>("StockSymbol").HasColumnType("TEXT").IsRequired();
            b.Property<decimal>("StockFactor").HasColumnType("TEXT");
            b.Property<string>("PurchaseSymbol").HasColumnType("TEXT").IsRequired();
            b.Property<decimal>("PurchaseFactor").HasColumnType("TEXT");
            b.Property<string>("SaleSymbol").HasColumnType("TEXT").IsRequired();
            b.Property<decimal>("SaleFactor").HasColumnType("TEXT");
            b.Property<int>("Version").HasColumnType("INTEGER");
            b.Property<bool>("Active").HasColumnType("INTEGER");
            b.HasIndex("TenantId", "DepartmentId");
            b.HasIndex("TenantId", "NameSearch");
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogDepartmentRow", null).WithMany().HasForeignKey("TenantId", "DepartmentId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Catalog.CatalogCodeRow", b =>
        {
            b.ToTable("CatalogCodes");
            b.HasKey("TenantId", "Code");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<string>("Code").HasColumnType("TEXT").IsRequired();
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<bool>("IsBarcode").HasColumnType("INTEGER");
            b.HasIndex("TenantId", "ProductId");
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany().HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Catalog.CatalogHistoryRow", b =>
        {
            b.ToTable("CatalogHistory");
            b.HasKey("TenantId", "ProductId", "Version");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("Version").HasColumnType("INTEGER");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("AtUtc").HasColumnType("TEXT");
            b.Property<string>("Snapshot").HasColumnType("TEXT").IsRequired();

            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany().HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
