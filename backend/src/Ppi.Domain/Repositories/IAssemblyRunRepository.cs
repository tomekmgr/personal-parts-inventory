namespace Ppi.Domain.Repositories;

public interface IAssemblyRunRepository
{
    /// <summary>Finds a run with its project, boards, steps and their parts, ready to be changed.</summary>
    Task<AssemblyRun?> FindAsync(Guid id, CancellationToken ct);

    void Add(AssemblyRun run);

    void Remove(AssemblyRun run);
}
