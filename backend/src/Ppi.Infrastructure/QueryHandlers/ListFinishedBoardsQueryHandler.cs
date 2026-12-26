using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Finished;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListFinishedBoardsQueryHandler(PpiDbContext db)
    : IQueryHandler<ListFinishedBoardsQuery, List<FinishedBoardDto>>
{
    public async Task<ErrorOr<List<FinishedBoardDto>>> HandleAsync(
        ListFinishedBoardsQuery query,
        CancellationToken ct
    )
    {
        var boards = await db
            .FinishedBoards.AsNoTracking()
            .Where(b => b.SaleId == null)
            .ToListAsync(ct);
        var names = await db.Projects.ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        return boards
            .OrderBy(b => b.FinishedOn)
            .ThenBy(b => b.AddedAt)
            .ThenBy(b => b.BoardNumber)
            .ThenBy(b => b.Id)
            .Select(b =>
                FinishedBoardDto.From(b, b.ProjectId is { } id ? names.GetValueOrDefault(id) : null)
            )
            .ToList();
    }
}
