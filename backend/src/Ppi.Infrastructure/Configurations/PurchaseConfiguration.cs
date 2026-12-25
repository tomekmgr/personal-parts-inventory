using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("CK_Purchases_Quantity", "\"Quantity\" >= 1"));

        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.UnitPrice).HasPrecision(18, Price.Decimals);
        builder.Property(p => p.Currency).HasMaxLength(3);

        builder
            .HasOne<Part>()
            .WithMany(p => p.Purchases)
            .HasForeignKey(p => p.PartId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
