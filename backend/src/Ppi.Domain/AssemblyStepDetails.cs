namespace Ppi.Domain;

/// <summary>What a step places on each board. <see cref="AssemblyStep"/> checks it.</summary>
/// <param name="Phase">The place of its phase in the list of phases, counted from 0.</param>
public sealed record AssemblyStepDetails(
    int? Phase,
    int? Quantity,
    Part? Part = null,
    string? References = null,
    string? Value = null
);
