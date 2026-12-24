using System.Text.Json.Serialization;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <param name="Steps">In mount order.</param>
public sealed record AssemblyRunDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    DateTimeOffset CreatedAt,
    IReadOnlyList<AssemblyBoardDto> Boards,
    IReadOnlyList<AssemblyStepDto> Steps
)
{
    public static AssemblyRunDto From(AssemblyRun run) =>
        new(
            run.Id,
            run.ProjectId,
            run.Project.Name,
            run.CreatedAt,
            [
                .. run
                    .Boards.OrderBy(b => b.Number)
                    .Select(b => new AssemblyBoardDto(b.Number, b.Status)),
            ],
            [
                .. run
                    .Steps.OrderBy(s => s.Position)
                    .Select(s => new AssemblyStepDto(
                        s.Id,
                        s.Session,
                        s.Part?.Name ?? s.Name,
                        s.References,
                        s.Value,
                        s.Quantity,
                        s.Part is null ? null : AssemblyPartDto.From(s.Part),
                        [.. s.Placements.Select(p => p.Board).Order()]
                    )),
            ]
        );
}

public sealed record AssemblyBoardDto(
    int Number,
    [property: JsonConverter(typeof(JsonStringEnumConverter<BoardStatus>))] BoardStatus Status
);

/// <param name="Quantity">How many pieces go on each board.</param>
/// <param name="Part">The part from the inventory, or null if there is none to count.</param>
/// <param name="PlacedOn">The numbers of the boards on which the step is done.</param>
public sealed record AssemblyStepDto(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AssemblySession>))]
        AssemblySession Session,
    string Name,
    string? References,
    string? Value,
    int Quantity,
    AssemblyPartDto? Part,
    IReadOnlyList<int> PlacedOn
);

public sealed record AssemblyPartDto(
    Guid Id,
    string? ManufacturerPartNumber,
    string? Package,
    string? Location,
    int QuantityInStock,
    bool NeedsCount,
    IReadOnlyList<SubstituteDto> Substitutes
)
{
    public static AssemblyPartDto From(Part part) =>
        new(
            part.Id,
            part.ManufacturerPartNumber,
            part.Package,
            part.Location,
            part.QuantityInStock,
            part.NeedsCount,
            SubstituteDto.ListFor(part)
        );
}

/// <param name="Finished">How many boards have every step done.</param>
/// <param name="SetAside">How many boards were set aside.</param>
public sealed record AssemblyRunSummaryDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    DateTimeOffset CreatedAt,
    int Boards,
    int Finished,
    int SetAside
);

/// <param name="Data">Null if the run has no picture of its board.</param>
public sealed record DrawingDto(string? Data);
