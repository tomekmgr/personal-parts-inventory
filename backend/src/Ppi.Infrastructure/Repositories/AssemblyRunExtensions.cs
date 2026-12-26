using Microsoft.EntityFrameworkCore;
using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal static class AssemblyRunExtensions
{
    /// <summary>
    /// Loads all that a run consists of, and the vendors, because a part's cost can depend on their prices.
    /// Split, because boards and placements multiply in a join.
    /// </summary>
    public static IQueryable<AssemblyRun> IncludeAll(this IQueryable<AssemblyRun> runs) =>
        runs.AsSplitQuery()
            .Include(r => r.Project)
                .ThenInclude(p => p.FixedCosts)
            .Include(r => r.Boards)
            .Include(r => r.Phases)
                .ThenInclude(p => p.Checks)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Part!)
                    .ThenInclude(p => p.SubstituteGroup!)
                        .ThenInclude(g => g.Parts)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Part!)
                    .ThenInclude(p => p.Vendors)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Placements)
                    .ThenInclude(p => p.Part!)
                        .ThenInclude(p => p.Vendors);
}
