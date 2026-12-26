using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class FinishedBoardRepository(PpiDbContext db) : IFinishedBoardRepository
{
    public Task<FinishedBoard?> FindAsync(Guid id, CancellationToken ct) =>
        db.FinishedBoards.FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<List<FinishedBoard>> FindByRunAsync(Guid runId, CancellationToken ct) =>
        db.FinishedBoards.Where(b => b.RunId == runId).ToListAsync(ct);

    public Task<List<FinishedBoard>> FindInStockAsync(
        Guid? projectId,
        string? projectName,
        CancellationToken ct
    ) =>
        db
            .FinishedBoards.Where(b => b.LeftOn == null && b.SaleId == null)
            .Where(b =>
                b.ProjectId == projectId && (projectId != null || b.ProjectName == projectName)
            )
            .ToListAsync(ct);

    public void Add(FinishedBoard board) => db.FinishedBoards.Add(board);

    public void Remove(FinishedBoard board) => db.FinishedBoards.Remove(board);
}
