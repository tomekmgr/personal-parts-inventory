using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.ProjectName).HasMaxLength(ProjectLimits.Name);
        builder.Property(s => s.UnitPrice).HasPrecision(18, Price.Decimals);
        builder.Property(s => s.Currency).HasMaxLength(3);
        builder.Property(s => s.Fee).HasPrecision(18, Price.Decimals);
        builder.Property(s => s.Note).HasMaxLength(Sale.NoteLength);
        builder.Ignore(s => s.Income);
        builder.HasIndex(s => s.SoldOn);

        builder
            .HasOne<Project>()
            .WithMany()
            .HasForeignKey(s => s.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);
        // Without the sale, its boards are in stock again.
        builder
            .HasMany(s => s.Boards)
            .WithOne()
            .HasForeignKey(b => b.SaleId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
