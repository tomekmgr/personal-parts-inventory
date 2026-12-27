using System.Text.Json.Serialization;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <param name="Phases">In their order.</param>
/// <param name="Steps">In mount order.</param>
/// <param name="Cost">What the parts cost that were placed so far, also on boards that were set aside.</param>
/// <param name="ExpectedCost">The same, plus today's cost of the parts that the run still has to place.</param>
public sealed record AssemblyRunDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    DateTimeOffset CreatedAt,
    IReadOnlyList<AssemblyBoardDto> Boards,
    IReadOnlyList<AssemblyPhaseDto> Phases,
    IReadOnlyList<AssemblyStepDto> Steps,
    CostDto Cost,
    CostDto ExpectedCost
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
                    .Select(b => new AssemblyBoardDto(
                        b.Number,
                        run.IsSetAside(b.Number),
                        run.IsFinished(b.Number),
                        CostDto.From(run.PlacedPieces(b.Number))
                    )),
            ],
            [
                .. run
                    .Phases.OrderBy(p => p.Position)
                    .Select(p => new AssemblyPhaseDto(
                        p.Id,
                        p.Name,
                        p.Kind,
                        [
                            .. p
                                .Checks.OrderBy(c => c.Board)
                                .Select(c => new AssemblyCheckDto(c.Board, c.Passed)),
                        ]
                    )),
            ],
            [
                .. run
                    .Steps.OrderBy(s => s.Position)
                    .Select(s => new AssemblyStepDto(
                        s.Id,
                        s.PhaseId,
                        s.Part?.Name ?? s.Name,
                        s.References,
                        s.Value,
                        s.Quantity,
                        s.UnitsEach,
                        s.Part is null ? null : AssemblyPartDto.From(s.Part),
                        [.. s.Placements.Select(p => p.Board).Order()]
                    )),
            ],
            CostDto.From(run.PlacedPieces()),
            CostDto.From(run.AllPieces())
        );
}

/// <param name="IsSetAside">Whether the board failed a test. It gets no more parts.</param>
/// <param name="IsFinished">Whether every phase is done on the board.</param>
/// <param name="Cost">What the parts cost that were placed on the board so far.</param>
public sealed record AssemblyBoardDto(int Number, bool IsSetAside, bool IsFinished, CostDto Cost);

/// <param name="Checks">The boards that were tested, or on which the work is marked as done.</param>
public sealed record AssemblyPhaseDto(
    Guid Id,
    string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PhaseKind>))] PhaseKind Kind,
    IReadOnlyList<AssemblyCheckDto> Checks
);

public sealed record AssemblyCheckDto(int Board, bool Passed);

/// <param name="Quantity">How many pieces go on each board.</param>
/// <param name="UnitsEach">How many units of an itemized part each piece takes. Otherwise 1.</param>
/// <param name="Part">The part from the inventory, or null if there is none to count.</param>
/// <param name="PlacedOn">The numbers of the boards on which the step is done.</param>
public sealed record AssemblyStepDto(
    Guid Id,
    Guid PhaseId,
    string Name,
    string? References,
    string? Value,
    int Quantity,
    int UnitsEach,
    AssemblyPartDto? Part,
    IReadOnlyList<int> PlacedOn
);

public sealed record AssemblyPartDto(
    Guid Id,
    string? ManufacturerPartNumber,
    string? Package,
    string? Location,
    int QuantityInStock,
    int PackSize,
    string? Unit,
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
            part.PackSize,
            part.Unit,
            part.NeedsCount,
            SubstituteDto.ListFor(part)
        );
}

/// <param name="Finished">How many boards have every phase done.</param>
/// <param name="NotInStock">How many of those were never put in the stock of finished boards.</param>
/// <param name="SetAside">How many boards were set aside.</param>
/// <param name="Cost">What the parts cost that were placed so far, also on boards that were set aside.</param>
/// <param name="ExpectedCost">The same, plus today's cost of the parts that the run still has to place.</param>
public sealed record AssemblyRunSummaryDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    DateTimeOffset CreatedAt,
    int Boards,
    int Finished,
    int NotInStock,
    int SetAside,
    CostDto Cost,
    CostDto ExpectedCost
)
{
    /// <param name="stocked">The numbers of its boards that are or were in the stock of finished boards.</param>
    public static AssemblyRunSummaryDto From(AssemblyRun run, IEnumerable<int> stocked)
    {
        var finished = run.FinishedBoards();
        return new(
            run.Id,
            run.ProjectId,
            run.Project.Name,
            run.CreatedAt,
            run.Boards.Count,
            finished.Count,
            finished.Except(stocked).Count(),
            run.Boards.Count(b => run.IsSetAside(b.Number)),
            CostDto.From(run.PlacedPieces()),
            CostDto.From(run.AllPieces())
        );
    }
}

/// <param name="Data">Null if the run has no picture of its board.</param>
public sealed record DrawingDto(string? Data);
