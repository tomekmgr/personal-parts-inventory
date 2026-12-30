namespace Ppi.Domain.Repositories;

public interface IProjectRepository
{
    /// <summary>Finds a project with its lines and their parts, and its flow, ready to be changed.</summary>
    Task<Project?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Returns the names of the projects that use a part.</summary>
    Task<List<string>> FindNamesUsingPartAsync(Guid partId, CancellationToken ct);

    /// <summary>Finds the projects that use a part, with their lines, ready to be changed.</summary>
    Task<List<Project>> FindUsingPartAsync(Guid partId, CancellationToken ct);

    void Add(Project project);

    void Remove(Project project);

    /// <summary>Finds the picture that belongs to the flow of a project.</summary>
    Task<ProjectDrawing?> FindDrawingAsync(Guid projectId, CancellationToken ct);

    void AddDrawing(ProjectDrawing drawing);
}
