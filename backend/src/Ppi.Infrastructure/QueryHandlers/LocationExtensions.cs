using Microsoft.EntityFrameworkCore;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

internal static class LocationExtensions
{
    /// <summary>
    /// Groups the ways that each location is written, with how many parts use each, most used first.
    /// Compared here and not in the database, whose rules for upper case depend on its locale.
    /// </summary>
    public static async Task<
        ILookup<string, (string Spelling, int Parts)>
    > ListLocationSpellingsAsync(this IQueryable<Part> parts, CancellationToken ct)
    {
        var spellings = await parts
            .Where(p => p.Location != null)
            .GroupBy(p => p.Location!)
            .Select(g => new { Spelling = g.Key, Parts = g.Count() })
            .ToListAsync(ct);
        return spellings
            .OrderByDescending(s => s.Parts)
            .ThenBy(s => s.Spelling, StringComparer.Ordinal)
            .ToLookup(
                s => s.Spelling,
                s => (s.Spelling, s.Parts),
                StringComparer.OrdinalIgnoreCase
            );
    }
}
