namespace Ppi.Domain;

/// <summary>What a user enters, or a bill of materials says, about a project line. <see cref="ProjectLine"/> checks it.</summary>
/// <param name="UnitsEach">How many units each piece takes. Needed if the part is itemized.</param>
public sealed record ProjectLineDetails(
    int? Quantity,
    string? References = null,
    string? Value = null,
    string? Footprint = null,
    string? PartNumber = null,
    int? UnitsEach = null
);
