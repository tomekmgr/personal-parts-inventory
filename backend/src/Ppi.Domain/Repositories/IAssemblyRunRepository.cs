namespace Ppi.Domain.Repositories;

public interface IAssemblyRunRepository
{
    /// <summary>Finds a run with its project, boards, steps and their parts, ready to be changed.</summary>
    Task<AssemblyRun?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Finds the runs that use or used a part, with their steps, ready to be changed.</summary>
    Task<List<AssemblyRun>> FindUsingPartAsync(Guid partId, CancellationToken ct);

    void Add(AssemblyRun run);

    void Remove(AssemblyRun run);

    Task<AssemblyDrawing?> FindDrawingAsync(Guid runId, CancellationToken ct);

    void AddDrawing(AssemblyDrawing drawing);
}
