using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130083000_AddSupplierOfferWithdrawal")]
public sealed class AddSupplierOfferWithdrawal : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("WithdrawalReason", "SupplierOffers", "TEXT", nullable: true);
        m.AddColumn<Guid>("WithdrawnBy", "SupplierOffers", "TEXT", nullable: true);
        m.AddColumn<DateTimeOffset>("WithdrawnAtUtc", "SupplierOffers", "TEXT", nullable: true);
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropColumn("WithdrawalReason", "SupplierOffers");
        m.DropColumn("WithdrawnBy", "SupplierOffers");
        m.DropColumn("WithdrawnAtUtc", "SupplierOffers");
    }
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => SupplierOfferWithdrawalMigrationModel.Build(modelBuilder);
}
internal static class SupplierOfferWithdrawalMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        SupplierOffersMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.SupplierOfferRow", b =>
        {
            b.Property<string>("WithdrawalReason").HasColumnType("TEXT");
            b.Property<Guid?>("WithdrawnBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset?>("WithdrawnAtUtc").HasColumnType("TEXT");
        });
    }
}
