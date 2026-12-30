using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ProjectFlowConfiguration : IEntityTypeConfiguration<ProjectFlow>
{
    public void Configure(EntityTypeBuilder<ProjectFlow> builder)
    {
        builder.HasKey(f => f.ProjectId);
        builder.Property(f => f.ProjectId).ValueGeneratedNever();

        builder.OwnsMany(f => f.Phases, phase => phase.MapToJson());
        builder.OwnsMany(f => f.Steps, step => step.ToJson());

        builder
            .HasOne<Project>()
            .WithOne(p => p.Flow)
            .HasForeignKey<ProjectFlow>(f => f.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
