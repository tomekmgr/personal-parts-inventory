using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Ppi.Domain;

namespace Ppi.Infrastructure.Configurations;

internal static class DefaultPhaseExtensions
{
    /// <summary>Keeps the phases in one column of their owner, because they are only used together and in order.</summary>
    internal static void MapToJson<TOwner>(
        this OwnedNavigationBuilder<TOwner, DefaultPhase> builder
    )
        where TOwner : class
    {
        builder.ToJson();
        builder.Property(p => p.Kind).HasConversion<string>();
    }
}
