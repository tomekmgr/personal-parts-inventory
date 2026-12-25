using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class PartVendorConfiguration : IEntityTypeConfiguration<PartVendor>
{
    public void Configure(EntityTypeBuilder<PartVendor> builder)
    {
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Sku).HasMaxLength(PartLimits.ShortText);
        builder.Property(v => v.Url).HasMaxLength(PartLimits.Url);
        builder.Property(v => v.UnitPrice).HasPrecision(18, Price.Decimals);
        builder.Property(v => v.Currency).HasMaxLength(3);

        builder
            .HasOne<Part>()
            .WithMany(p => p.Vendors)
            .HasForeignKey(v => v.PartId)
            .OnDelete(DeleteBehavior.Cascade);
        builder
            .HasOne(v => v.Vendor)
            .WithMany()
            .HasForeignKey(v => v.VendorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
