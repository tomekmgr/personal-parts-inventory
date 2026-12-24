using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetDrawingQueryHandler(PpiDbContext db)
    : IQueryHandler<GetDrawingQuery, DrawingDto>
{
    public async Task<ErrorOr<DrawingDto>> HandleAsync(
        GetDrawingQuery query,
        CancellationToken ct
    ) =>
        new DrawingDto(
            await db
                .AssemblyDrawings.Where(d => d.RunId == query.RunId)
                .Select(d => d.Data)
                .FirstOrDefaultAsync(ct)
        );
}
