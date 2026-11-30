using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
public sealed class LocalDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => AdvancedPurchasingTermsMigrationModel.Build(modelBuilder);
}

// Frozen I05 migration metadata; future migrations must add a new snapshot without changing this historical model.
internal static class InitialLocalModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "11.0.0");
        modelBuilder.Entity("RetailOS.Persistence.Local.MovementRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("MovementId").HasColumnType("TEXT");
            b.Property<Guid>("DeviceId").HasColumnType("TEXT");
            b.Property<Guid>("ProductId").HasColumnType("TEXT");
            b.Property<decimal>("Quantity").HasColumnType("TEXT");
            b.Property<DateTimeOffset>("OccurredAtUtc").HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId", "MovementId");
            b.ToTable("InventoryMovements");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.OutboxRow", b =>
        {
            b.Property<long>("Sequence").ValueGeneratedOnAdd().HasColumnType("INTEGER");
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<Guid>("MovementId").HasColumnType("TEXT");
            b.Property<Guid>("DeviceId").HasColumnType("TEXT");
            b.Property<string>("Kind").IsRequired().HasColumnType("TEXT");
            b.Property<string>("Payload").IsRequired().HasColumnType("TEXT");
            b.Property<DateTimeOffset>("OccurredAtUtc").HasColumnType("TEXT");
            b.Property<bool>("Acknowledged").HasColumnType("INTEGER");
            b.HasKey("Sequence");
            b.HasIndex("TenantId", "BranchId", "MovementId").IsUnique();
            b.HasIndex("TenantId", "BranchId", "Acknowledged", "Sequence");
            b.ToTable("Outbox");
        });
        modelBuilder.Entity("RetailOS.Persistence.Local.OutboxRow", b =>
        {
            b.HasOne("RetailOS.Persistence.Local.MovementRow", null)
                .WithOne().HasForeignKey("RetailOS.Persistence.Local.OutboxRow", "TenantId", "BranchId", "MovementId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
