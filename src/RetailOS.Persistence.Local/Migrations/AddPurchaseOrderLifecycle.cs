using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130080000_AddPurchaseOrderLifecycle")]
public sealed class AddPurchaseOrderLifecycle : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("RequestHash", "PurchaseOrders", type: "TEXT", nullable: true);
        m.AddColumn<string>("CancellationReason", "PurchaseOrders", type: "TEXT", nullable: true);
        m.AddColumn<Guid>("CancelledBy", "PurchaseOrders", type: "TEXT", nullable: true);
        m.AddColumn<DateTimeOffset>("CancelledAtUtc", "PurchaseOrders", type: "TEXT", nullable: true);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropColumn("CancelledAtUtc", "PurchaseOrders");
        m.DropColumn("CancelledBy", "PurchaseOrders");
        m.DropColumn("CancellationReason", "PurchaseOrders");
        m.DropColumn("RequestHash", "PurchaseOrders");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => PurchaseOrderLifecycleMigrationModel.Build(modelBuilder);
}

internal static class PurchaseOrderLifecycleMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        MasterAssociationMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Inventory.PurchaseOrderRow", b =>
        {
            b.Property<string>("RequestHash").HasColumnType("TEXT");
            b.Property<string>("CancellationReason").HasColumnType("TEXT");
            b.Property<Guid?>("CancelledBy").HasColumnType("TEXT");
            b.Property<DateTimeOffset?>("CancelledAtUtc").HasColumnType("TEXT");
        });
    }
}
