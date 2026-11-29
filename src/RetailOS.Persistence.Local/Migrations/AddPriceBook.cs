using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129020000_AddPriceBook")]
public sealed class AddPriceBook : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PriceLists",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                NormalizedName = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PriceLists", x => new { x.TenantId, x.Id });

            });
        migrationBuilder.CreateIndex("IX_PriceLists_TenantId_NormalizedName", "PriceLists", new[] { "TenantId", "NormalizedName" }, unique: true);
        migrationBuilder.CreateTable(
            name: "PriceRules",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductVersion = table.Column<int>(type: "INTEGER", nullable: false),
                ListId = table.Column<Guid>(type: "TEXT", nullable: false),
                BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                Version = table.Column<int>(type: "INTEGER", nullable: false),
                Cost = table.Column<decimal>(type: "TEXT", nullable: false),
                Method = table.Column<int>(type: "INTEGER", nullable: false),
                Value = table.Column<decimal>(type: "TEXT", nullable: false),
                Increment = table.Column<decimal>(type: "TEXT", nullable: false),
                MinimumMargin = table.Column<decimal>(type: "TEXT", nullable: false),
                MinimumQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
                ValidFrom = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ValidUntil = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PriceRules", x => new { x.TenantId, x.Id });
                table.ForeignKey("FK_PriceRules_CatalogProducts_TenantId_ProductId", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PriceRules_PriceLists_TenantId_ListId", x => new { x.TenantId, x.ListId }, "PriceLists", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_PriceRules_TenantId_ProductId_ListId", "PriceRules", new[] { "TenantId", "ProductId", "ListId" });
        migrationBuilder.CreateIndex("IX_PriceRules_TenantId_ListId", "PriceRules", new[] { "TenantId", "ListId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PriceRules");
        migrationBuilder.DropTable("PriceLists");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => PriceMigrationModel.Build(modelBuilder);
}

internal static class PriceMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        CatalogMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Pricing.PriceListRow", b =>
        {
            b.ToTable("PriceLists");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<string>("Name").HasColumnType("TEXT").IsRequired();
            b.Property<string>("NormalizedName").HasColumnType("TEXT").IsRequired();
            b.HasKey("TenantId", "Id");
            b.HasIndex("TenantId", "NormalizedName").IsUnique();

        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Pricing.PriceRuleRow", b =>
        {
            b.ToTable("PriceRules");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("ProductVersion").HasColumnType("INTEGER");
            b.Property<Guid>("ListId").HasColumnType("TEXT");
            b.Property<Guid?>("BranchId").HasColumnType("TEXT");
            b.Property<int>("Version").HasColumnType("INTEGER");
            b.Property<decimal>("Cost").HasColumnType("TEXT");
            b.Property<int>("Method").HasColumnType("INTEGER");
            b.Property<decimal>("Value").HasColumnType("TEXT");
            b.Property<decimal>("Increment").HasColumnType("TEXT");
            b.Property<decimal>("MinimumMargin").HasColumnType("TEXT");
            b.Property<decimal>("MinimumQuantity").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("ValidFrom").HasColumnType("TEXT");
            b.Property<DateTimeOffset?>("ValidUntil").HasColumnType("TEXT");
            b.Property<Guid>("ActorId").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("TEXT");
            b.HasKey("TenantId", "Id");
            b.HasIndex("TenantId", "ProductId", "ListId");
            b.HasIndex("TenantId", "ListId");
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany().HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Pricing.PriceListRow", null).WithMany().HasForeignKey("TenantId", "ListId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
