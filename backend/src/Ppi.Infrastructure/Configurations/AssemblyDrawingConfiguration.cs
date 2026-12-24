using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyDrawingConfiguration : IEntityTypeConfiguration<AssemblyDrawing>
{
    public void Configure(EntityTypeBuilder<AssemblyDrawing> builder)
    {
        builder.HasKey(d => d.RunId);
        builder.Property(d => d.RunId).ValueGeneratedNever();

        builder
            .HasOne<AssemblyRun>()
            .WithOne()
            .HasForeignKey<AssemblyDrawing>(d => d.RunId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
