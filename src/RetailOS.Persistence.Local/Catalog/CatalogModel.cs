using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Catalog;

internal static class CatalogModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CatalogDepartmentRow>(b =>
        {
            b.ToTable("CatalogDepartments");
            b.HasKey(x => new { x.TenantId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.Name).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.NormalizedName).HasColumnType("TEXT").IsRequired();
            b.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();

        });
        modelBuilder.Entity<CatalogProductRow>(b =>
        {
            b.ToTable("CatalogProducts");
            b.HasKey(x => new { x.TenantId, x.Id });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.DepartmentId).HasColumnType("TEXT");
            b.Property(x => x.Sku).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.MasterTemplateId).HasColumnType("TEXT");
            b.HasIndex(x => new { x.TenantId, x.MasterTemplateId }).IsUnique();
            b.Property(x => x.Name).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.NameSearch).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.Kind).HasColumnType("INTEGER");
            b.Property(x => x.Dimension).HasColumnType("INTEGER");
            b.Property(x => x.StockSymbol).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.StockFactor).HasColumnType("TEXT");
            b.Property(x => x.PurchaseSymbol).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.PurchaseFactor).HasColumnType("TEXT");
            b.Property(x => x.SaleSymbol).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.SaleFactor).HasColumnType("TEXT");
            b.Property(x => x.Version).HasColumnType("INTEGER");
            b.Property(x => x.Active).HasColumnType("INTEGER");
            b.HasIndex(x => new { x.TenantId, x.DepartmentId });
            b.HasIndex(x => new { x.TenantId, x.NameSearch });
            b.HasOne<CatalogDepartmentRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.DepartmentId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CatalogCodeRow>(b =>
        {
            b.ToTable("CatalogCodes");
            b.HasKey(x => new { x.TenantId, x.Code });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.Code).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.IsBarcode).HasColumnType("INTEGER");
            b.HasIndex(x => new { x.TenantId, x.ProductId });
            b.HasOne<CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CatalogHistoryRow>(b =>
        {
            b.ToTable("CatalogHistory");
            b.HasKey(x => new { x.TenantId, x.ProductId, x.Version });
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.Version).HasColumnType("INTEGER");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.AtUtc).HasColumnType("TEXT");
            b.Property(x => x.Snapshot).HasColumnType("TEXT").IsRequired();

            b.HasOne<CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

internal sealed class CatalogDepartmentRow
{
    public Guid TenantId { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
}

internal sealed class CatalogProductRow
{
    public Guid TenantId { get; set; }
    public Guid Id { get; set; }
    public Guid DepartmentId { get; set; }
    public string Sku { get; set; } = "";
    public string? MasterTemplateId { get; set; }
    public string Name { get; set; } = "";
    public string NameSearch { get; set; } = "";
    public int Kind { get; set; }
    public int Dimension { get; set; }
    public string StockSymbol { get; set; } = "";
    public decimal StockFactor { get; set; }
    public string PurchaseSymbol { get; set; } = "";
    public decimal PurchaseFactor { get; set; }
    public string SaleSymbol { get; set; } = "";
    public decimal SaleFactor { get; set; }
    public int Version { get; set; }
    public bool Active { get; set; }
}

internal sealed class CatalogCodeRow
{
    public Guid TenantId { get; set; }
    public string Code { get; set; } = "";
    public Guid ProductId { get; set; }
    public bool IsBarcode { get; set; }
}

internal sealed class CatalogHistoryRow
{
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public int Version { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset AtUtc { get; set; }
    public string Snapshot { get; set; } = "";
}
