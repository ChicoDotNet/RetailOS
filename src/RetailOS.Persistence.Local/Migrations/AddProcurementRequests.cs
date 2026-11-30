using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130084000_AddProcurementRequests")]
public sealed class AddProcurementRequests : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("ProductSuppliers", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false),
            BranchId = t.Column<Guid>("TEXT", nullable: false),
            ProductId = t.Column<Guid>("TEXT", nullable: false),
            SupplierId = t.Column<Guid>("TEXT", nullable: false),
            SupplierSku = t.Column<string>("TEXT", nullable: true),
            RecordedBy = t.Column<Guid>("TEXT", nullable: false),
            RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ProductSuppliers", x => new { x.TenantId, x.BranchId, x.ProductId, x.SupplierId });
            t.ForeignKey("FK_ProductSuppliers_CatalogProducts", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_ProductSuppliers_Suppliers", x => new { x.TenantId, x.SupplierId }, "Suppliers", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_ProductSuppliers_TenantId_ProductId", "ProductSuppliers", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_ProductSuppliers_TenantId_SupplierId", "ProductSuppliers", new[] { "TenantId", "SupplierId" });
        m.CreateTable("ProcurementRequests", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false),
            BranchId = t.Column<Guid>("TEXT", nullable: false),
            Id = t.Column<Guid>("TEXT", nullable: false),
            ProductId = t.Column<Guid>("TEXT", nullable: false),
            ProductVersion = t.Column<int>("INTEGER", nullable: false),
            Sku = t.Column<string>("TEXT", nullable: false),
            ProductName = t.Column<string>("TEXT", nullable: false),
            Quantity = t.Column<decimal>("TEXT", nullable: false),
            PurchaseUnit = t.Column<string>("TEXT", nullable: false),
            PurchaseFactorToStock = t.Column<decimal>("TEXT", nullable: false),
            ResponseDeadline = t.Column<DateOnly>("TEXT", nullable: false),
            Purpose = t.Column<string>("TEXT", nullable: false),
            CandidatesJson = t.Column<string>("TEXT", nullable: false),
            Status = t.Column<int>("INTEGER", nullable: false),
            CreatedBy = t.Column<Guid>("TEXT", nullable: false),
            CreatedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false),
            ReleasedBy = t.Column<Guid>("TEXT", nullable: true),
            ReleasedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: true),
            ReleaseReason = t.Column<string>("TEXT", nullable: true),
            CompletedBy = t.Column<Guid>("TEXT", nullable: true),
            CompletedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: true),
            CompletionReason = t.Column<string>("TEXT", nullable: true)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_ProcurementRequests", x => new { x.TenantId, x.BranchId, x.Id });
            t.ForeignKey("FK_ProcurementRequests_CatalogProducts", x => new { x.TenantId, x.ProductId }, "CatalogProducts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_ProcurementRequests_TenantId_ProductId", "ProcurementRequests", new[] { "TenantId", "ProductId" });
        m.CreateIndex("IX_ProcurementRequests_TenantId_BranchId_ProductId", "ProcurementRequests", new[] { "TenantId", "BranchId", "ProductId" });
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("ProcurementRequests");
        m.DropTable("ProductSuppliers");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => ProcurementRequestsMigrationModel.Build(modelBuilder);
}

internal static class ProcurementRequestsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        SupplierOfferWithdrawalMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.ProductSupplierRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<string>("SupplierSku").HasColumnType("TEXT");
            b.Property<Guid>("RecordedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "ProductId", "SupplierId");
            b.HasIndex("TenantId", "ProductId");
            b.HasIndex("TenantId", "SupplierId");
            b.ToTable("ProductSuppliers");
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierRow", null).WithMany()
                .HasForeignKey("TenantId", "SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.ProcurementRequestRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<int>("ProductVersion").HasColumnType("INTEGER");
            b.Property<string>("Sku").IsRequired().HasColumnType("TEXT");
            b.Property<string>("ProductName").IsRequired().HasColumnType("TEXT");
            b.Property<decimal>("Quantity").HasColumnType("TEXT");
            b.Property<string>("PurchaseUnit").IsRequired().HasColumnType("TEXT");
            b.Property<decimal>("PurchaseFactorToStock").HasColumnType("TEXT");
            b.Property<DateOnly>("ResponseDeadline").HasColumnType("TEXT");
            b.Property<string>("Purpose").IsRequired().HasColumnType("TEXT");
            b.Property<string>("CandidatesJson").IsRequired().HasColumnType("TEXT");
            b.Property<int>("Status").HasColumnType("INTEGER");
            b.Property<Guid>("CreatedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("TEXT");
            b.Property<Guid?>("ReleasedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset?>("ReleasedAtUtc").HasColumnType("TEXT");
            b.Property<string>("ReleaseReason").HasColumnType("TEXT");
            b.Property<Guid?>("CompletedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset?>("CompletedAtUtc").HasColumnType("TEXT");
            b.Property<string>("CompletionReason").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "ProductId");
            b.HasIndex("TenantId", "BranchId", "ProductId");
            b.ToTable("ProcurementRequests");
            b.HasOne("RetailOS.Persistence.Local.Catalog.CatalogProductRow", null).WithMany()
                .HasForeignKey("TenantId", "ProductId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
