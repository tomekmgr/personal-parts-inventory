using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyPhaseConfiguration : IEntityTypeConfiguration<AssemblyPhase>
{
    public void Configure(EntityTypeBuilder<AssemblyPhase> builder)
    {
        builder.ToTable("AssemblyPhases");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(AssemblyLimits.PhaseName);
        builder.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);

        builder
            .HasOne<AssemblyRun>()
            .WithMany(r => r.Phases)
            .HasForeignKey(p => p.RunId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
