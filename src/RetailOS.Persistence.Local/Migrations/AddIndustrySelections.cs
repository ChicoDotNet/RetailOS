using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130050000_AddIndustrySelections")]
public sealed class AddIndustrySelections : Migration
{
    protected override void Up(MigrationBuilder m) => m.CreateTable("IndustrySelections", table => new
    {
        TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
        BranchId = table.Column<Guid>(type: "TEXT", nullable: false),
        ModuleIdsJson = table.Column<string>(type: "TEXT", nullable: false)
    }, constraints: table => table.PrimaryKey("PK_IndustrySelections", x => new { x.TenantId, x.BranchId }));

    protected override void Down(MigrationBuilder m) => m.DropTable("IndustrySelections");
    protected override void BuildTargetModel(ModelBuilder modelBuilder) => IndustryMigrationModel.Build(modelBuilder);
}

internal static class IndustryMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        TrainingRefundMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Plugins.IndustrySelectionRow", b =>
        {
            b.Property<Guid>("TenantId").HasColumnType("TEXT");
            b.Property<Guid>("BranchId").HasColumnType("TEXT");
            b.Property<string>("ModuleIdsJson").IsRequired().HasColumnType("TEXT");
            b.HasKey("TenantId", "BranchId");
            b.ToTable("IndustrySelections");
        });
    }
}
