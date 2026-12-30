using System.Text.Json.Serialization;
using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <summary>What a user enters to start a run.</summary>
public sealed record AssemblyRunInput
{
    public Guid ProjectId { get; init; }

    /// <summary>How many boards to build.</summary>
    public int? Boards { get; init; }

    /// <summary>What happens on each board, in this order.</summary>
    public IReadOnlyList<AssemblyPhaseInput?>? Phases { get; init; }

    /// <summary>The steps in mount order.</summary>
    public IReadOnlyList<AssemblyStepInput?>? Steps { get; init; }
}

public sealed record AssemblyPhaseInput(
    string? Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PhaseKind>))] PhaseKind? Kind
);

/// <summary>Every phase that the run should have, in the new order.</summary>
public sealed record PhasesInput(IReadOnlyList<PhaseChangeInput?>? Phases);

/// <param name="Id">The phase of the run to keep. Leave it out to add a new one.</param>
/// <param name="Kind">Only for a new phase. One that the run has keeps its kind.</param>
/// <param name="TakesStepsOf">The phases that are removed, and whose steps go to the end of this one.</param>
public sealed record PhaseChangeInput(
    Guid? Id,
    string? Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PhaseKind>))] PhaseKind? Kind,
    IReadOnlyList<Guid>? TakesStepsOf = null
);

public sealed record AssemblyStepInput
{
    /// <summary>The place of its phase in the list of phases, counted from 0.</summary>
    public int? Phase { get; init; }
    public Guid? PartId { get; init; }
    public string? References { get; init; }
    public string? Value { get; init; }

    /// <summary>How many pieces go on each board.</summary>
    public int? Quantity { get; init; }

    /// <summary>How many units each piece takes, such as 6 pins. Needed if the part is itemized.</summary>
    public int? UnitsEach { get; init; }
}

/// <summary>Steps on boards to mark as placed, or as not placed.</summary>
public sealed record PlacementsInput(IReadOnlyList<PlacementInput>? Placements);

public sealed record PlacementInput(Guid StepId, int Board);

/// <summary>The substitute to use for a step from now on.</summary>
public sealed record StepPartInput(Guid PartId);

/// <summary>Every step of the run, in the new mount order.</summary>
public sealed record MountOrderInput(IReadOnlyList<MountOrderStepInput>? Steps);

public sealed record MountOrderStepInput(Guid Id, Guid PhaseId);

/// <param name="Passed">Whether the board passed the test, or the work is done. Null to remove the result.</param>
public sealed record CheckInput(bool? Passed);

public sealed record DrawingInput(string? Data);
