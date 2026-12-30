using Ppi.Application.Assembly;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Projects;

/// <param name="FixedCosts">What each board costs besides its parts.</param>
/// <param name="Phases">What new runs start with. Empty if the project has no phases of its own.</param>
/// <param name="SellPrice">What one board is sold for, or null.</param>
public sealed record ProjectDto(
    Guid Id,
    string Name,
    string? Notes,
    int PlannedQuantity,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ProjectLineDto> Lines,
    IReadOnlyList<FixedCostDto> FixedCosts,
    IReadOnlyList<DefaultPhaseDto> Phases,
    decimal? SellPrice,
    string? SellCurrency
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
                        l.UnitsEach,
                        l.Part is null ? null : ProjectPartDto.From(l.Part)
                    )),
            ],
            [
                .. project
                    .FixedCosts.OrderBy(c => c.Position)
                    .Select(c => new FixedCostDto(c.Name, c.Amount, c.Currency)),
            ],
            [.. project.Phases.Select(DefaultPhaseDto.From)],
            project.SellPrice,
            project.SellCurrency
        );
}

/// <param name="Amount">What it adds to the cost of one board.</param>
public sealed record FixedCostDto(string Name, decimal Amount, string Currency);

/// <param name="Quantity">How many pieces one board needs.</param>
/// <param name="UnitsEach">How many units of an itemized part each piece takes. Otherwise 1.</param>
/// <param name="Part">The part from the inventory, or null while none is chosen.</param>
public sealed record ProjectLineDto(
    Guid Id,
    string? References,
    string? Value,
    string? Footprint,
    string? PartNumber,
    int Quantity,
    int UnitsEach,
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
    int PackSize,
    string? Unit,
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
            part.PackSize,
            part.Unit,
            SubstituteDto.ListFor(part)
        );
}

/// <param name="Parts">How many different parts one board has. Each line without a part counts as one.</param>
/// <param name="LinesWithoutPart">How many lines still need a part.</param>
/// <param name="PiecesPerBoard">How many pieces go on one board, of all parts together.</param>
/// <param name="SellPrice">What one board is sold for. Null if the user didn't say.</param>
public sealed record ProjectSummaryDto(
    Guid Id,
    string Name,
    string? Notes,
    int Parts,
    int LinesWithoutPart,
    int PiecesPerBoard,
    MoneyDto? SellPrice,
    DateTimeOffset UpdatedAt
);
