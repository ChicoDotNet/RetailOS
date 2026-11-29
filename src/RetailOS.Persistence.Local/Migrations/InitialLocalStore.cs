using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261129000000_InitialLocalStore")]
public sealed class InitialLocalStore : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InventoryMovements",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                MovementId = table.Column<Guid>(type: "TEXT", nullable: false),
                DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_InventoryMovements", x => new { x.TenantId, x.BranchId, x.MovementId }));
        migrationBuilder.CreateTable(
            name: "Outbox",
            columns: table => new
            {
                Sequence = table.Column<long>(type: "INTEGER", nullable: false).Annotation("Sqlite:Autoincrement", true),
                TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
                MovementId = table.Column<Guid>(type: "TEXT", nullable: false),
                DeviceId = table.Column<Guid>(type: "TEXT", nullable: false),
                Kind = table.Column<string>(type: "TEXT", nullable: false),
                Payload = table.Column<string>(type: "TEXT", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                Acknowledged = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Outbox", x => x.Sequence);
                table.ForeignKey("FK_Outbox_InventoryMovements_TenantId_BranchId_MovementId",
                    x => new { x.TenantId, x.BranchId, x.MovementId }, "InventoryMovements",
                    new[] { "TenantId", "BranchId", "MovementId" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_Outbox_TenantId_BranchId_MovementId", "Outbox",
            new[] { "TenantId", "BranchId", "MovementId" }, unique: true);
        migrationBuilder.CreateIndex("IX_Outbox_TenantId_BranchId_Acknowledged_Sequence", "Outbox",
            new[] { "TenantId", "BranchId", "Acknowledged", "Sequence" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("Outbox");
        migrationBuilder.DropTable("InventoryMovements");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => InitialLocalModel.Build(modelBuilder);
}
