using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class AssemblyBoardConfiguration : IEntityTypeConfiguration<AssemblyBoard>
{
    public void Configure(EntityTypeBuilder<AssemblyBoard> builder)
    {
        builder.ToTable("AssemblyBoards");
        builder.HasKey(b => new { b.RunId, b.Number });
        builder.Property(b => b.Number).ValueGeneratedNever();
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);

        builder
            .HasOne<AssemblyRun>()
            .WithMany(r => r.Boards)
            .HasForeignKey(b => b.RunId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
