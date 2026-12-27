using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyPlacementConfiguration : IEntityTypeConfiguration<AssemblyPlacement>
{
    public void Configure(EntityTypeBuilder<AssemblyPlacement> builder)
    {
        // The key also makes sure that a step can't take its parts twice for the same board.
        builder.ToTable("AssemblyPlacements");
        builder.HasKey(p => new { p.StepId, p.Board });
        builder.Property(p => p.UnitsEach).HasDefaultValue(1).HasSentinel(1);
        builder.Property(p => p.Board).ValueGeneratedNever();
        builder.Property(p => p.UnitCost).HasPrecision(18, Price.Decimals);
        builder.Property(p => p.Currency).HasMaxLength(3);
        builder.Ignore(p => p.Cost);

        builder
            .HasOne<AssemblyStep>()
            .WithMany(s => s.Placements)
            .HasForeignKey(p => p.StepId)
            .OnDelete(DeleteBehavior.Cascade);

        // An old run doesn't stop the user from deleting a part.
        builder
            .HasOne(p => p.Part)
            .WithMany()
            .HasForeignKey(p => p.PartId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
