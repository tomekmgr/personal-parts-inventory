using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable(t =>
            t.HasCheckConstraint("CK_Projects_PlannedQuantity", "\"PlannedQuantity\" >= 0")
        );

        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(ProjectLimits.Name);
        builder.Property(p => p.Notes).HasMaxLength(ProjectLimits.Notes);

        builder.Property(p => p.SellPrice).HasPrecision(18, Price.Decimals);
        builder.Property(p => p.SellCurrency).HasMaxLength(3);

        builder.OwnsMany(p => p.Phases, phase => phase.MapToJson());

        builder.HasIndex(p => p.Name);
    }
}
