using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130085000_AddRequestOffers")]
public sealed class AddRequestOffers : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("RequestOffers", t => new
        {
            TenantId = t.Column<Guid>("TEXT", nullable: false), BranchId = t.Column<Guid>("TEXT", nullable: false),
            OfferId = t.Column<Guid>("TEXT", nullable: false), RequestId = t.Column<Guid>("TEXT", nullable: false),
            RecordedBy = t.Column<Guid>("TEXT", nullable: false), RecordedAtUtc = t.Column<DateTimeOffset>("TEXT", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_RequestOffers", x => new { x.TenantId, x.BranchId, x.OfferId });
            t.ForeignKey("FK_RequestOffers_SupplierOffers", x => new { x.TenantId, x.BranchId, x.OfferId },
                "SupplierOffers", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_RequestOffers_ProcurementRequests", x => new { x.TenantId, x.BranchId, x.RequestId },
                "ProcurementRequests", new[] { "TenantId", "BranchId", "Id" }, onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_RequestOffers_TenantId_BranchId_RequestId", "RequestOffers", new[] { "TenantId", "BranchId", "RequestId" });
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("RequestOffers");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => RequestOffersMigrationModel.Build(modelBuilder);
}
internal static class RequestOffersMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        ProcurementRequestsMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.RequestOfferRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT"); b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("OfferId").HasColumnType("TEXT"); b.Property<Guid>("RequestId").HasColumnType("TEXT");
            b.Property<Guid>("RecordedBy").HasColumnType("TEXT"); b.Property<DateTimeOffset>("RecordedAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "OfferId"); b.HasIndex("TenantId", "BranchId", "RequestId");
            b.ToTable("RequestOffers");
            b.HasOne("RetailOS.Persistence.Local.Inventory.SupplierOfferRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "OfferId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("RetailOS.Persistence.Local.Inventory.ProcurementRequestRow", null).WithMany()
                .HasForeignKey("TenantId", "BranchId", "RequestId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
