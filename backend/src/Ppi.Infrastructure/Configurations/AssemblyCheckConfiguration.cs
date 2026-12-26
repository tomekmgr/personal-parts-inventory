using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyCheckConfiguration : IEntityTypeConfiguration<AssemblyCheck>
{
    public void Configure(EntityTypeBuilder<AssemblyCheck> builder)
    {
        builder.ToTable("AssemblyChecks");
        builder.HasKey(c => new { c.PhaseId, c.Board });
        builder.Property(c => c.Board).ValueGeneratedNever();

        builder
            .HasOne<AssemblyPhase>()
            .WithMany(p => p.Checks)
            .HasForeignKey(c => c.PhaseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
