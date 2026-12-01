using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130091000_AddSupplierCredits")]
public sealed class AddSupplierCredits : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("SupplierCredits", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false),
            BranchId = t.Column<Guid>("TEXT", nullable: false),
            Id = t.Column<Guid>("TEXT", nullable: false),
            PayableId = t.Column<Guid>("TEXT", nullable: false),
            ReturnId = t.Column<Guid>("TEXT", nullable: false),
            SupplierId = t.Column<Guid>("TEXT", nullable: false),
            Reference = t.Column<string>("TEXT", nullable: false),
            IssueDate = t.Column<DateOnly>("TEXT", nullable: false),
            Amount = t.Column<decimal>("TEXT", nullable: false),
            RecordedBy = t.Column<Guid>("TEXT", nullable: false),
            RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_SupplierCredits", x => new { x.TenantId, x.BranchId, x.Id });
            t.ForeignKey("FK_SupplierCredits_SupplierPayables", x => new { x.TenantId, x.BranchId, x.PayableId },
                "SupplierPayables", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_SupplierCredits_SupplierReturns", x => new { x.TenantId, x.BranchId, x.ReturnId },
                "SupplierReturns", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SupplierCredits_TenantId_BranchId_PayableId", "SupplierCredits", new[] { "TenantId", "BranchId", "PayableId" });
        m.CreateIndex("IX_SupplierCredits_TenantId_BranchId_ReturnId", "SupplierCredits", new[] { "TenantId", "BranchId", "ReturnId" }, unique: true);
        m.CreateIndex("IX_SupplierCredits_TenantId_SupplierId_Reference", "SupplierCredits", new[] { "TenantId", "SupplierId", "Reference" }, unique: true);
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("SupplierCredits");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierCreditsMigrationModel.Build(modelBuilder);
}
internal static class SupplierCreditsMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        SupplierReturnsMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierCreditRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("Id").HasColumnType("TEXT");
            b.Property<Guid>("PayableId").HasColumnType("TEXT");
            b.Property<Guid>("ReturnId").HasColumnType("TEXT");
            b.Property<Guid>("SupplierId").HasColumnType("TEXT");
            b.Property<string>("Reference").IsRequired().HasColumnType("TEXT");
            b.Property<DateOnly>("IssueDate").HasColumnType("TEXT");
            b.Property<decimal>("Amount").HasColumnType("TEXT");
            b.Property<Guid>("RecordedBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "Id");
            b.HasIndex("TenantId", "BranchId", "PayableId");
            b.HasIndex("TenantId", "BranchId", "ReturnId").IsUnique();
            b.HasIndex("TenantId", "SupplierId", "Reference").IsUnique();
            b.ToTable("SupplierCredits");
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierPayableRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "PayableId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierReturnRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "ReturnId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
