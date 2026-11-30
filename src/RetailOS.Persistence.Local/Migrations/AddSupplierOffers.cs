using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130082000_AddSupplierOffers")]
public sealed class AddSupplierOffers : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierOffers", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false),
            BranchId = t.Column<Guid>("TEXT", nullable: false),
            Id = t.Column<Guid>("TEXT", nullable: false),
            ProductId = t.Column<Guid>("TEXT", nullable: false),
            ProductVersion = t.Column<int>("INTEGER", nullable: false),
            SupplierId = t.Column<Guid>("TEXT", nullable: false),
            Reference = t.Column<string>("TEXT", nullable: false),
            UnitCost = t.Column<decimal>("TEXT", nullable: false),
            MinimumQuantity = t.Column<decimal>("TEXT", nullable: false),
            ValidFrom = t.Column<DateOnly>("TEXT", nullable: false),
            ValidUntil = t.Column<DateOnly>("TEXT", nullable: false),
            LeadDays = t.Column<int>("INTEGER", nullable: false),
            PurchaseUnit = t.Column<string>("TEXT", nullable: false),
            PurchaseFactorToStock = t.Column<decimal>("TEXT", nullable: false),
            RecordedBy = t.Column<Guid>("TEXT", nullable: false),
            RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_SupplierOffers", x => new { x.TenantId, x.BranchId, x.Id });
            t.ForeignKey("FK_SupplierOffers_CatalogProducts", x => new { x.TenantId, x.ProductId },
                "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_SupplierOffers_Suppliers", x => new { x.TenantId, x.SupplierId },
                "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierOffers_TenantId_BranchId_ProductId_SupplierId_Reference", "SupplierOffers",
            new[] { "TenantId", "BranchId", "ProductId", "SupplierId", "Reference" }, unique: true);
        m.CreateIndex("IX_SupplierOffers_TenantId_ProductId", "SupplierOffers", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_SupplierOffers_TenantId_SupplierId", "SupplierOffers", new[] { "TenantId", "SupplierId" });
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("SupplierOffers");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierOffersMigrationModel.Build(modelBuilder);
}

internal static class SupplierOffersMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        SupplierPayablesMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierOfferRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("ProductVersion").HasColumnType("INTEGER");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<string>("Reference").IsRequired().HasColumnType("TEXT");
            b.Property<decimal>("UnitCost").HasColumnType("TEXT");
            b.Property<decimal>("MinimumQuantity").HasColumnType("TEXT");
            b.Property<DateOnly>("ValidFrom").HasColumnType("TEXT");
            b.Property<DateOnly>("ValidUntil").HasColumnType("TEXT");
            b.Property<int>("LeadDays").HasColumnType("INTEGER");
            b.Property<string>("PurchaseUnit").IsRequired().HasColumnType("TEXT");
            b.Property<decimal>("PurchaseFactorToStock").HasColumnType("TEXT");
            b.Property<Guid>("RecordedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "ProductId", "SupplierId", "Reference").IsUnique();
            b.HasIndex("TenantId", "ProductId"); b.HasIndex("TenantId", "SupplierId");
            b.ToTable("SupplierOffers");
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
