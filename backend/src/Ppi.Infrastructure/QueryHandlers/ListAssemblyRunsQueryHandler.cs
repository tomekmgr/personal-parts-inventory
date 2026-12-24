using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListAssemblyRunsQueryHandler(PpiDbContext db)
    : IQueryHandler<ListAssemblyRunsQuery, List<AssemblyRunSummaryDto>>
{
    public async Task<ErrorOr<List<AssemblyRunSummaryDto>>> HandleAsync(
        ListAssemblyRunsQuery query,
        CancellationToken ct
    ) =>
        await db
            .AssemblyRuns.OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new AssemblyRunSummaryDto(
                r.Id,
                r.ProjectId,
                r.Project.Name,
                r.CreatedAt,
                r.Boards.Count,
                r.Boards.Count(b =>
                    b.Status != BoardStatus.SetAside
                    && r.Steps.All(s => s.Placements.Any(p => p.Board == b.Number))
                ),
                r.Boards.Count(b => b.Status == BoardStatus.SetAside)
            ))
            .ToListAsync(ct);
}
