using Microsoft.EntityFrameworkCore;
using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal static class AssemblyRunExtensions
{
    /// <summary>Loads all that a run consists of. Split, because boards and placements multiply in a join.</summary>
    public static IQueryable<AssemblyRun> IncludeAll(this IQueryable<AssemblyRun> runs) =>
        runs.AsSplitQuery()
            .Include(r => r.Project)
            .Include(r => r.Boards)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Part!)
                    .ThenInclude(p => p.SubstituteGroup!)
                        .ThenInclude(g => g.Parts)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Placements)
                    .ThenInclude(p => p.Part);
}
