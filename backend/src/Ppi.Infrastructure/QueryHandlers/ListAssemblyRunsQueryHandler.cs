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
        var runs = await db
            .AssemblyRuns.AsNoTrackingWithIdentityResolution()
            .IncludeAll()
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct);
        return runs.ConvertAll(AssemblyRunSummaryDto.From);
    }
}
