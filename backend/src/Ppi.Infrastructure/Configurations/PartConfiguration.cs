using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class PartConfiguration : IEntityTypeConfiguration<Part>
{
    public void Configure(EntityTypeBuilder<Part> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Parts_QuantityInStock", "\"QuantityInStock\" >= 0");
            t.HasCheckConstraint("CK_Parts_PackSize", "\"PackSize\" >= 1");
        });

        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(PartLimits.Name);
        builder.Property(p => p.ManufacturerPartNumber).HasMaxLength(PartLimits.ShortText);
        builder.Property(p => p.Manufacturer).HasMaxLength(PartLimits.ShortText);
        builder.Property(p => p.Category).HasMaxLength(PartLimits.ShortText);
        builder.Property(p => p.Package).HasMaxLength(PartLimits.ShortText);
        builder.Property(p => p.Location).HasMaxLength(PartLimits.ShortText);
        builder.Property(p => p.Notes).HasMaxLength(PartLimits.Notes);

        builder.Property(p => p.PackSize).HasDefaultValue(1).HasSentinel(1);
        builder.Property(p => p.Unit).HasMaxLength(PartLimits.Unit);

        builder.Property(p => p.AverageCost).HasPrecision(18, Price.Decimals);
        builder.Property(p => p.CostCurrency).HasMaxLength(3);

        builder.Ignore(p => p.Cost);
        builder.Ignore(p => p.Stock);
        builder.Ignore(p => p.PooledStock);
        builder.Ignore(p => p.Substitutes);

        builder.HasIndex(p => p.Name);
    }
}
