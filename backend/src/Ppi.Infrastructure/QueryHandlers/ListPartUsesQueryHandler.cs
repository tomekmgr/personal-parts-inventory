using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListPartUsesQueryHandler(PpiDbContext db)
    : IQueryHandler<ListPartUsesQuery, List<PartUseDto>>
{
    public async Task<ErrorOr<List<PartUseDto>>> HandleAsync(
        ListPartUsesQuery query,
        CancellationToken ct
    ) =>
        await db
            .Projects.SelectMany(p => p.Lines, (project, line) => new { project, line })
            .Where(use => use.line.PartId == query.PartId)
            .OrderBy(use => use.project.Name)
            .ThenBy(use => use.project.Id)
            .ThenBy(use => use.line.Position)
            .Select(use => new PartUseDto(
                use.line.Id,
                use.project.Name,
                use.line.References,
                use.line.Quantity,
                use.line.UnitsEach
            ))
            .ToListAsync(ct);
}
