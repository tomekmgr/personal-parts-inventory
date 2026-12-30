using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ProjectDrawingConfiguration : IEntityTypeConfiguration<ProjectDrawing>
{
    public void Configure(EntityTypeBuilder<ProjectDrawing> builder)
    {
        builder.HasKey(d => d.ProjectId);
        builder.Property(d => d.ProjectId).ValueGeneratedNever();

        // The picture goes when the user removes the flow.
        builder
            .HasOne<ProjectFlow>()
            .WithOne()
            .HasForeignKey<ProjectDrawing>(d => d.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
