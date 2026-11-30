using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RetailOS.Persistence.Local.Migrations;

[DbContext(typeof(LocalDbContext))]
[Migration("20261130060000_AddMasterAssociation")]
public sealed class AddMasterAssociation : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("MasterTemplateId", "CatalogProducts", type: "TEXT", nullable: true);
        m.CreateIndex("IX_CatalogProducts_TenantId_MasterTemplateId", "CatalogProducts",
            new[] { "TenantId", "MasterTemplateId" }, unique: true);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropIndex("IX_CatalogProducts_TenantId_MasterTemplateId", "CatalogProducts");
        m.DropColumn("MasterTemplateId", "CatalogProducts");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => MasterAssociationMigrationModel.Build(modelBuilder);
}

internal static class MasterAssociationMigrationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        IndustryMigrationModel.Build(modelBuilder);
        modelBuilder.Entity("RetailOS.Persistence.Local.Catalog.CatalogProductRow", b =>
        {
            b.Property<string>("MasterTemplateId").HasColumnType("TEXT");
            b.HasIndex("TenantId", "MasterTemplateId").IsUnique();
        });
    }
}
