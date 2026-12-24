using Microsoft.EntityFrameworkCore;

namespace Ppi.Api.Data;

public class PpiDbContext(DbContextOptions<PpiDbContext> options) : DbContext(options)
{
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<PartVendor> PartVendors => Set<PartVendor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Part>(part =>
        {
            part.Property(p => p.Id).ValueGeneratedNever();
            part.Property(p => p.Name).HasMaxLength(PartLimits.Name);
            part.Property(p => p.ManufacturerPartNumber).HasMaxLength(PartLimits.ShortText);
            part.Property(p => p.Manufacturer).HasMaxLength(PartLimits.ShortText);
            part.Property(p => p.Category).HasMaxLength(PartLimits.ShortText);
            part.Property(p => p.Package).HasMaxLength(PartLimits.ShortText);
            part.Property(p => p.Location).HasMaxLength(PartLimits.ShortText);
            part.Property(p => p.Notes).HasMaxLength(PartLimits.Notes);
            part.HasIndex(p => p.Name);
            part.ToTable(t => t.HasCheckConstraint("CK_Parts_QuantityInStock", "\"QuantityInStock\" >= 0"));
        });

        modelBuilder.Entity<Vendor>(vendor =>
        {
            vendor.Property(v => v.Id).ValueGeneratedNever();
            vendor.Property(v => v.Name).HasMaxLength(PartLimits.ShortText);
            vendor.Property(v => v.NormalizedName).HasMaxLength(PartLimits.ShortText);
            vendor.HasIndex(v => v.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<PartVendor>(offer =>
        {
            offer.Property(o => o.Id).ValueGeneratedNever();
            offer.Property(o => o.Sku).HasMaxLength(PartLimits.ShortText);
            offer.Property(o => o.Url).HasMaxLength(PartLimits.Url);
            offer.Property(o => o.UnitPrice).HasPrecision(18, 6);
            offer.Property(o => o.Currency).HasMaxLength(3);
            offer.HasOne<Part>().WithMany(p => p.Vendors).HasForeignKey(o => o.PartId).OnDelete(DeleteBehavior.Cascade);
            offer.HasOne(o => o.Vendor).WithMany().HasForeignKey(o => o.VendorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
