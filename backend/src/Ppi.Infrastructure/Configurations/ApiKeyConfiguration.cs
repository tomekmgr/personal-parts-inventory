using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.HasKey(k => k.Service);
        builder.Property(k => k.Service).HasMaxLength(PartLimits.ShortText);
        builder.Property(k => k.Token).HasMaxLength(ApiKey.MaxLength);
        builder.Property(k => k.Secret).HasMaxLength(ApiKey.MaxLength);
    }
}
