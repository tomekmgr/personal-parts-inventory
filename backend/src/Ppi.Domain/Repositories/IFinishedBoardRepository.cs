namespace Ppi.Domain.Repositories;

public interface IFinishedBoardRepository
{
    Task<FinishedBoard?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the boards of a run that are or were in stock.</summary>
    Task<List<FinishedBoard>> FindByRunAsync(Guid runId, CancellationToken ct);

    /// <summary>Returns the boards of a project that are in stock.</summary>
    /// <param name="projectId">Null for a project that was deleted. Its boards are found by its name.</param>
    Task<List<FinishedBoard>> FindInStockAsync(
        Guid? projectId,
        string? projectName,
        CancellationToken ct
    );

    void Add(FinishedBoard board);

    void Remove(FinishedBoard board);
}
