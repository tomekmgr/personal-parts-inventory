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
    )
    {
        var placed = await db
            .AssemblySteps.SelectMany(
                s => s.Placements,
                (s, p) =>
                    new
                    {
                        s.RunId,
                        StepId = s.Id,
                        s.Quantity,
                        p.UnitCost,
                        p.Currency,
                        p.CostIsEstimated,
                    }
            )
            .ToListAsync(ct);
        var costs = placed.ToLookup(
            p => p.RunId,
            p => new PlacedPieces(
                p.StepId,
                p.Quantity,
                p.UnitCost is { } amount ? new(amount, p.Currency!, p.CostIsEstimated) : null
            )
        );
        var runs = await db
            .AssemblyRuns.OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.ProjectId,
                ProjectName = r.Project.Name,
                r.CreatedAt,
                Boards = r.Boards.Count,
                Finished = r.Boards.Count(b =>
                    b.Status != BoardStatus.SetAside
                    && r.Steps.All(s => s.Placements.Any(p => p.Board == b.Number))
                ),
                SetAside = r.Boards.Count(b => b.Status == BoardStatus.SetAside),
            })
            .ToListAsync(ct);
        return runs.ConvertAll(r => new AssemblyRunSummaryDto(
            r.Id,
            r.ProjectId,
            r.ProjectName,
            r.CreatedAt,
            r.Boards,
            r.Finished,
            r.SetAside,
            CostDto.From(costs[r.Id])
        ));
    }
}
