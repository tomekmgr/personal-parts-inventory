using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyRunConfiguration : IEntityTypeConfiguration<AssemblyRun>
{
    public void Configure(EntityTypeBuilder<AssemblyRun> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder
            .HasOne(r => r.Project)
            .WithMany()
            .HasForeignKey(r => r.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
