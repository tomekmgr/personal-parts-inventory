namespace Ppi.Domain;

/// <summary>
/// The picture of the board that belongs to a <see cref="ProjectFlow"/>. Kept apart from it,
/// because it is large and only the browser reads it.
/// </summary>
public sealed class ProjectDrawing
{
    // For EF Core.
    private ProjectDrawing() { }

    public Guid ProjectId { get; private set; }

    /// <summary>The shapes to draw, in the format of the frontend.</summary>
    public string Data { get; private set; } = null!;

    /// <summary>Copies the picture of a run.</summary>
    public static ProjectDrawing Create(Guid projectId, AssemblyDrawing drawing) =>
        new() { ProjectId = projectId, Data = drawing.Data };

    public void Replace(AssemblyDrawing drawing) => Data = drawing.Data;
}
