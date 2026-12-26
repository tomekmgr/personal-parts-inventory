using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class PriceSettingsConfiguration : IEntityTypeConfiguration<PriceSettings>
{
    public void Configure(EntityTypeBuilder<PriceSettings> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.VatRate).HasPrecision(5, 2);
    }
}
