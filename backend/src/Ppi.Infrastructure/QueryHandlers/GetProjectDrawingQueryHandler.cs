using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Application.Projects;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetProjectDrawingQueryHandler(PpiDbContext db)
    : IQueryHandler<GetProjectDrawingQuery, DrawingDto>
{
    public async Task<ErrorOr<DrawingDto>> HandleAsync(
        GetProjectDrawingQuery query,
        CancellationToken ct
    ) =>
        new DrawingDto(
            await db
                .ProjectDrawings.Where(d => d.ProjectId == query.ProjectId)
                .Select(d => d.Data)
                .FirstOrDefaultAsync(ct)
        );
}
