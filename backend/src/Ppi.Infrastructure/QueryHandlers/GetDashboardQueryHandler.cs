using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Dashboard;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetDashboardQueryHandler(PpiDbContext db)
    : IQueryHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<ErrorOr<DashboardDto>> HandleAsync(
        GetDashboardQuery query,
        CancellationToken ct
    )
    {
        // One snapshot for both reads, so a part can't be missing because a project changed in between.
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead,
            ct
        );
        var projects = await db
            .Projects.AsNoTracking()
            .Include(p => p.Lines)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
        var parts = await db
            .Parts.AsNoTracking()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .Where(p =>
                db.ProjectLines.Any(l => l.PartId == p.Id)
                || db.AssemblySteps.Any(s => s.PartId == p.Id)
            )
            .ToListAsync(ct);
        var runs = await db
            .AssemblyRuns.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.Boards)
            .Include(r => r.Steps)
                .ThenInclude(s => s.Placements)
            .ToListAsync(ct);
        return DashboardDto.From(projects, parts, runs);
    }
}
