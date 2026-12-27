using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ProjectLineConfiguration : IEntityTypeConfiguration<ProjectLine>
{
    public void Configure(EntityTypeBuilder<ProjectLine> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("CK_ProjectLines_Quantity", "\"Quantity\" >= 1"));

        builder.Property(l => l.UnitsEach).HasDefaultValue(1).HasSentinel(1);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.References).HasMaxLength(ProjectLimits.References);
        builder.Property(l => l.Value).HasMaxLength(ProjectLimits.LineText);
        builder.Property(l => l.Footprint).HasMaxLength(ProjectLimits.LineText);
        builder.Property(l => l.PartNumber).HasMaxLength(ProjectLimits.LineText);

        builder
            .HasOne<Project>()
            .WithMany(p => p.Lines)
            .HasForeignKey(l => l.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        // A part that a project needs can't be deleted, so that projects don't silently lose parts.
        builder
            .HasOne(l => l.Part)
            .WithMany()
            .HasForeignKey(l => l.PartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
