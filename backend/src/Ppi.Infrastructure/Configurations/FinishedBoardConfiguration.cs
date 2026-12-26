using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class FinishedBoardConfiguration : IEntityTypeConfiguration<FinishedBoard>
{
    public void Configure(EntityTypeBuilder<FinishedBoard> builder)
    {
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.ProjectName).HasMaxLength(ProjectLimits.Name);
        builder.Property(b => b.LeftFor).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.LeaveNote).HasMaxLength(FinishedBoard.NoteLength);
        builder.Ignore(b => b.IsInStock);

        // Boards that exist stay in stock, whatever happens to the plans for them.
        builder
            .HasOne<Project>()
            .WithMany()
            .HasForeignKey(b => b.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);
        builder
            .HasOne<AssemblyRun>()
            .WithMany()
            .HasForeignKey(b => b.RunId)
            .OnDelete(DeleteBehavior.SetNull);
        // A board of a run can't be in stock twice.
        builder.HasIndex(b => new { b.RunId, b.BoardNumber }).IsUnique();

        builder.OwnsMany(
            b => b.Costs,
            cost =>
            {
                cost.ToTable("FinishedBoardCosts");
                cost.WithOwner().HasForeignKey("BoardId");
                cost.HasKey("BoardId", nameof(FinishedBoardCost.Currency));
                cost.Property(c => c.Amount).HasPrecision(18, Price.Decimals);
                cost.Property(c => c.Currency).HasMaxLength(3);
            }
        );
    }
}
