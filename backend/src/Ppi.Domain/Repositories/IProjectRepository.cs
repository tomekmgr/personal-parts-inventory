namespace Ppi.Domain.Repositories;

public interface IProjectRepository
{
    /// <summary>Finds a project with its lines and their parts, ready to be changed.</summary>
    Task<Project?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the names of the projects that use a part.</summary>
    Task<List<string>> FindNamesUsingPartAsync(Guid partId, CancellationToken ct);

    void Add(Project project);

    void Remove(Project project);
}
