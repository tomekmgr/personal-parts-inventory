using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Projects;

public sealed record ProjectDto(
    Guid Id,
    string Name,
    string? Notes,
    int PlannedQuantity,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ProjectLineDto> Lines
)
{
    public static ProjectDto From(Project project) =>
        new(
            project.Id,
            project.Name,
            project.Notes,
            project.PlannedQuantity,
            project.CreatedAt,
            project.UpdatedAt,
            [
                .. project
                    .Lines.OrderBy(l => l.Position)
                    .Select(l => new ProjectLineDto(
                        l.Id,
                        l.References,
                        l.Value,
                        l.Footprint,
                        l.PartNumber,
                        l.Quantity,
                        l.Part is null ? null : ProjectPartDto.From(l.Part)
                    )),
            ]
        );
}

/// <param name="Quantity">How many pieces one board needs.</param>
/// <param name="Part">The part from the inventory, or null while none is chosen.</param>
public sealed record ProjectLineDto(
    Guid Id,
    string? References,
    string? Value,
    string? Footprint,
    string? PartNumber,
    int Quantity,
    ProjectPartDto? Part
);

/// <summary>What a project shows of a part in the inventory.</summary>
public sealed record ProjectPartDto(
    Guid Id,
    string Name,
    string? ManufacturerPartNumber,
    string? Manufacturer,
    string? Package,
    int QuantityInStock,
    IReadOnlyList<SubstituteDto> Substitutes
)
{
    public static ProjectPartDto From(Part part) =>
        new(
            part.Id,
            part.Name,
            part.ManufacturerPartNumber,
            part.Manufacturer,
            part.Package,
            part.QuantityInStock,
            SubstituteDto.ListFor(part)
        );
}

/// <param name="Parts">How many different parts one board has. Each line without a part counts as one.</param>
/// <param name="LinesWithoutPart">How many lines still need a part.</param>
/// <param name="PiecesPerBoard">How many pieces go on one board, of all parts together.</param>
public sealed record ProjectSummaryDto(
    Guid Id,
    string Name,
    string? Notes,
    int Parts,
    int LinesWithoutPart,
    int PiecesPerBoard,
    DateTimeOffset UpdatedAt
);
