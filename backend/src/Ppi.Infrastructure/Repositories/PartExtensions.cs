using Microsoft.EntityFrameworkCore;
using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal static class PartExtensions
{
    /// <summary>
    /// Loads what can replace each part. Split, because substitutes and vendors multiply in a join.
    /// Without tracking, use <c>AsNoTrackingWithIdentityResolution</c>, because a group leads back to its parts.
    /// </summary>
    public static IQueryable<Part> IncludeSubstitutes(this IQueryable<Part> parts) =>
        parts.AsSplitQuery().Include(p => p.SubstituteGroup!).ThenInclude(g => g.Parts);
}
