using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Dashboard;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetDashboardQueryHandler(PpiDbContext db)
    : IQueryHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<ErrorOr<DashboardDto>> HandleAsync(
        GetDashboardQuery query,
        CancellationToken ct
    )
    {
        // One snapshot for all reads, so a part can't be missing because a project changed in between.
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead,
            ct
        );
        var projects = await db
            .Projects.AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Lines)
            .Include(p => p.FixedCosts)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
        // All of them, because any part can turn out to be similar to a missing one.
        var parts = await db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .ToListAsync(ct);
        var runs = await db
            .AssemblyRuns.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Boards)
            .Include(r => r.Phases)
                .ThenInclude(p => p.Checks)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Placements)
            .ToListAsync(ct);
        var finished = await db
            .FinishedBoards.Where(b => b.LeftOn == null && b.SaleId == null && b.ProjectId != null)
            .GroupBy(b => b.ProjectId!.Value)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), ct);
        return DashboardDto.From(projects, parts, runs, finished);
    }
}
