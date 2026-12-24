namespace Ppi.Domain;

/// <summary>What a user enters, or a bill of materials says, about a project line. <see cref="ProjectLine"/> checks it.</summary>
public sealed record ProjectLineDetails(
    int? Quantity,
    string? References = null,
    string? Value = null,
    string? Footprint = null,
    string? PartNumber = null
);
