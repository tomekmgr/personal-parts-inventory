using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Application.Projects;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListProjectsQueryHandler(PpiDbContext db)
    : IQueryHandler<ListProjectsQuery, List<ProjectSummaryDto>>
{
    public async Task<ErrorOr<List<ProjectSummaryDto>>> HandleAsync(
        ListProjectsQuery query,
        CancellationToken ct
    ) =>
        await db
            .Projects.OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => new ProjectSummaryDto(
                p.Id,
                p.Name,
                p.Notes,
                p.Lines.Where(l => l.PartId != null).Select(l => l.PartId).Distinct().Count()
                    + p.Lines.Count(l => l.PartId == null),
                p.Lines.Count(l => l.PartId == null),
                p.Lines.Sum(l => l.Quantity),
                p.SellPrice == null ? null : new MoneyDto(p.SellPrice.Value, p.SellCurrency!),
                p.UpdatedAt
            ))
            .ToListAsync(ct);
}
