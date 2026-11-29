using Microsoft.EntityFrameworkCore;

namespace RetailOS.Persistence.Local.Pricing;

internal static class PriceModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PriceListRow>(b =>
        {
            b.ToTable("PriceLists");
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.Name).HasColumnType("TEXT").IsRequired();
            b.Property(x => x.NormalizedName).HasColumnType("TEXT").IsRequired();
            b.HasKey(x => new { x.TenantId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();

        });
        modelBuilder.Entity<PriceRuleRow>(b =>
        {
            b.ToTable("PriceRules");
            b.Property(x => x.TenantId).HasColumnType("TEXT");
            b.Property(x => x.Id).HasColumnType("TEXT");
            b.Property(x => x.ProductId).HasColumnType("TEXT");
            b.Property(x => x.ProductVersion).HasColumnType("INTEGER");
            b.Property(x => x.ListId).HasColumnType("TEXT");
            b.Property(x => x.BranchId).HasColumnType("TEXT");
            b.Property(x => x.Version).HasColumnType("INTEGER");
            b.Property(x => x.Cost).HasColumnType("TEXT");
            b.Property(x => x.Method).HasColumnType("INTEGER");
            b.Property(x => x.Value).HasColumnType("TEXT");
            b.Property(x => x.Increment).HasColumnType("TEXT");
            b.Property(x => x.MinimumMargin).HasColumnType("TEXT");
            b.Property(x => x.MinimumQuantity).HasColumnType("TEXT");
            b.Property(x => x.ValidFrom).HasColumnType("TEXT");
            b.Property(x => x.ValidUntil).HasColumnType("TEXT");
            b.Property(x => x.ActorId).HasColumnType("TEXT");
            b.Property(x => x.CreatedAt).HasColumnType("TEXT");
            b.HasKey(x => new { x.TenantId, x.Id });
            b.HasIndex(x => new { x.TenantId, x.ProductId, x.ListId });
            b.HasIndex(x => new { x.TenantId, x.ListId });
            b.HasOne<RetailOS.Persistence.Local.Catalog.CatalogProductRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<RetailOS.Persistence.Local.Pricing.PriceListRow>().WithMany().HasForeignKey(x => new { x.TenantId, x.ListId }).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

internal sealed class PriceListRow
{
    public Guid TenantId { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
}

internal sealed class PriceRuleRow
{
    public Guid TenantId { get; set; }
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public int ProductVersion { get; set; }
    public Guid ListId { get; set; }
    public Guid? BranchId { get; set; }
    public int Version { get; set; }
    public decimal Cost { get; set; }
    public int Method { get; set; }
    public decimal Value { get; set; }
    public decimal Increment { get; set; }
    public decimal MinimumMargin { get; set; }
    public decimal MinimumQuantity { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    public Guid ActorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
