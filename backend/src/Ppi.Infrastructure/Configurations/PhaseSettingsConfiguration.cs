using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class PhaseSettingsConfiguration : IEntityTypeConfiguration<PhaseSettings>
{
    public void Configure(EntityTypeBuilder<PhaseSettings> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.OwnsMany(s => s.Phases, phase => phase.MapToJson());
    }
}
