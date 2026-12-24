namespace Ppi.Domain;

/// <summary>What a step places on each board. <see cref="AssemblyStep"/> checks it.</summary>
public sealed record AssemblyStepDetails(
    AssemblySession? Session,
    int? Quantity,
    Part? Part = null,
    string? References = null,
    string? Value = null
);
