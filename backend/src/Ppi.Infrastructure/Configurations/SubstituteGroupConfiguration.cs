using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class SubstituteGroupConfiguration : IEntityTypeConfiguration<SubstituteGroup>
{
    public void Configure(EntityTypeBuilder<SubstituteGroup> builder)
    {
        builder.ToTable("SubstituteGroups");
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder
            .HasMany(g => g.Parts)
            .WithOne(p => p.SubstituteGroup)
            .HasForeignKey(p => p.SubstituteGroupId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
