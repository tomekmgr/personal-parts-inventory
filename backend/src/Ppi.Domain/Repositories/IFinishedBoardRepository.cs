namespace Ppi.Domain.Repositories;

public interface IFinishedBoardRepository
{
    Task<FinishedBoard?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the boards of a run that are or were in stock.</summary>
    Task<List<FinishedBoard>> FindByRunAsync(Guid runId, CancellationToken ct);

    void Add(FinishedBoard board);

    void Remove(FinishedBoard board);
}
