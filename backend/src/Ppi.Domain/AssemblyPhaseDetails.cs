namespace Ppi.Domain;

/// <summary>A phase that the user wants in a run. <see cref="AssemblyPhase"/> checks it.</summary>
public sealed record AssemblyPhaseDetails(string? Name, PhaseKind? Kind);
