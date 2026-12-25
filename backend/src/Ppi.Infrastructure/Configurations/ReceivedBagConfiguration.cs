using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ReceivedBagConfiguration : IEntityTypeConfiguration<ReceivedBag>
{
    public void Configure(EntityTypeBuilder<ReceivedBag> builder)
    {
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.OrderNumber).HasMaxLength(PartLimits.ShortText);
        builder.Property(b => b.InvoiceLine).HasMaxLength(PartLimits.ShortText);
        builder.Property(b => b.Sku).HasMaxLength(PartLimits.ShortText);

        // Without its part, a bag is no longer in stock, so it can be scanned again.
        builder
            .HasOne<Part>()
            .WithMany()
            .HasForeignKey(b => b.PartId)
            .OnDelete(DeleteBehavior.Cascade);
        // Not unique, because a vendor can split one order line over several bags.
        builder.HasIndex(b => new { b.OrderNumber, b.Sku });
        builder.HasIndex(b => b.InvoiceLine).IsUnique();
    }
}
