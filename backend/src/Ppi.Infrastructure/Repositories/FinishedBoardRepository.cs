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

    public void Add(FinishedBoard board) => db.FinishedBoards.Add(board);

    public void Remove(FinishedBoard board) => db.FinishedBoards.Remove(board);
}
