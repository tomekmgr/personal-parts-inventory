using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListAssemblyRunsQueryHandler(PpiDbContext db)
    : IQueryHandler<ListAssemblyRunsQuery, List<AssemblyRunSummaryDto>>
{
    public async Task<ErrorOr<List<AssemblyRunSummaryDto>>> HandleAsync(
        ListAssemblyRunsQuery query,
        CancellationToken ct
    )
    {
        // One snapshot for all reads. A run that is added in between would leave the others without steps.
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead,
            ct
        );
        var runs = await db
            .AssemblyRuns.AsNoTrackingWithIdentityResolution()
            .IncludeAll()
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct);
        var stocked = (
            await db
                .FinishedBoards.Where(b => b.RunId != null)
                .Select(b => new { b.RunId, b.BoardNumber })
                .ToListAsync(ct)
        ).ToLookup(b => b.RunId!.Value, b => b.BoardNumber!.Value);
        return runs.ConvertAll(run => AssemblyRunSummaryDto.From(run, stocked[run.Id]));
    }
}
