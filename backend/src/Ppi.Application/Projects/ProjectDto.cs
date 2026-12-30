using Ppi.Application.Assembly;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Projects;

/// <param name="FixedCosts">What each board costs besides its parts.</param>
/// <param name="Phases">What new runs start with. Empty if the project has no phases of its own.</param>
/// <param name="Flow">The mount order that the user saved from a run, or null.</param>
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
    ProjectFlowDto? Flow,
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
            project.Flow is null ? null : ProjectFlowDto.From(project.Flow),
            project.SellPrice,
            project.SellCurrency
        );
}

/// <param name="Phases">The phases that the steps were in when the user saved them.</param>
/// <param name="Steps">In mount order.</param>
public sealed record ProjectFlowDto(
    DateTimeOffset SavedAt,
    IReadOnlyList<DefaultPhaseDto> Phases,
    IReadOnlyList<FlowStepDto> Steps
)
{
    public static ProjectFlowDto From(ProjectFlow flow) =>
        new(
            flow.SavedAt,
            [.. flow.Phases.Select(DefaultPhaseDto.From)],
            [.. flow.Steps.Select(s => new FlowStepDto(s.Phase, s.PartId, s.References, s.Value))]
        );
}

/// <param name="Phase">The place of its phase in the phases of the flow, counted from 0.</param>
/// <param name="PartId">The part that the run used. It can be gone from the inventory by now.</param>
public sealed record FlowStepDto(int Phase, Guid? PartId, string? References, string? Value);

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
