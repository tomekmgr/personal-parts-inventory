namespace Ppi.Domain;

/// <summary>
/// How the user builds a project: the phases, which steps are in each, and the mount order. It is a copy of
/// what a run had when the user saved it, so later changes to that run don't touch it.
/// Created through <see cref="Project.SaveFlow"/>, because it can't exist without its project.
/// </summary>
public sealed class ProjectFlow
{
    private readonly List<DefaultPhase> _phases = [];
    private readonly List<FlowStep> _steps = [];

    // For EF Core.
    private ProjectFlow() { }

    public Guid ProjectId { get; private set; }
    public DateTimeOffset SavedAt { get; private set; }

    /// <summary>
    /// The phases that the steps were in, in their order. <see cref="Project.Phases"/> says which phases a new
    /// run gets, because the user can change those later.
    /// </summary>
    public IReadOnlyCollection<DefaultPhase> Phases => _phases.AsReadOnly();

    /// <summary>In mount order.</summary>
    public IReadOnlyCollection<FlowStep> Steps => _steps.AsReadOnly();

    internal static ProjectFlow Create(Guid projectId) => new() { ProjectId = projectId };

    internal void Replace(
        IEnumerable<DefaultPhase> phases,
        IEnumerable<FlowStep> steps,
        DateTimeOffset now
    )
    {
        _phases.Clear();
        _phases.AddRange(phases);
        _steps.Clear();
        _steps.AddRange(steps);
        SavedAt = now;
    }
}
