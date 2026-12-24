using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Projects;

/// <summary>What a user enters to create a project or to replace one.</summary>
public sealed record ProjectInput
{
    public string? Name { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<ProjectLineInput?>? Lines { get; init; }
}

public sealed record ProjectLineInput
{
    public string? References { get; init; }
    public string? Value { get; init; }
    public string? Footprint { get; init; }
    public string? PartNumber { get; init; }

    /// <summary>How many pieces one board needs.</summary>
    public int? Quantity { get; init; }

    /// <summary>The part from the inventory. Leave this and <see cref="NewPart"/> out if there is none yet.</summary>
    public Guid? PartId { get; init; }

    /// <summary>
    /// A part to add to the inventory for this line, with 0 in stock unless it says otherwise.
    /// If the inventory has its manufacturer part number by now, that part is used instead.
    /// </summary>
    public PartInput? NewPart { get; init; }

    internal ProjectLineDetails ToDetails() =>
        new(Quantity, References, Value, Footprint, PartNumber);
}
