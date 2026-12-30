namespace Ppi.Domain;

/// <summary>A phase that a run should have from now on. <see cref="AssemblyRun.ChangePhases"/> checks it.</summary>
/// <param name="Id">The phase of the run to keep. Null adds a new one.</param>
/// <param name="Kind">Only for a new phase. One that the run has keeps its kind.</param>
/// <param name="TakesStepsOf">The phases that are removed, and whose steps go to the end of this one.</param>
public sealed record PhaseChange(
    Guid? Id,
    string? Name,
    PhaseKind? Kind,
    IReadOnlyCollection<Guid> TakesStepsOf
);
