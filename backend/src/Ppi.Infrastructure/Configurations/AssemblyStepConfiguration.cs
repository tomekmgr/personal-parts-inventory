using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyStepConfiguration : IEntityTypeConfiguration<AssemblyStep>
{
    public void Configure(EntityTypeBuilder<AssemblyStep> builder)
    {
        builder.ToTable(t =>
            t.HasCheckConstraint("CK_AssemblySteps_Quantity", "\"Quantity\" >= 1")
        );

        builder.Property(s => s.UnitsEach).HasDefaultValue(1).HasSentinel(1);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(ProjectLimits.LineText);
        builder.Property(s => s.References).HasMaxLength(ProjectLimits.References);
        builder.Property(s => s.Value).HasMaxLength(ProjectLimits.LineText);

        builder
            .HasOne<AssemblyRun>()
            .WithMany(r => r.Steps)
            .HasForeignKey(s => s.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<AssemblyPhase>()
            .WithMany()
            .HasForeignKey(s => s.PhaseId)
            .OnDelete(DeleteBehavior.Cascade);

        // The step keeps its name, so an old run doesn't stop the user from deleting a part.
        builder
            .HasOne(s => s.Part)
            .WithMany()
            .HasForeignKey(s => s.PartId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
