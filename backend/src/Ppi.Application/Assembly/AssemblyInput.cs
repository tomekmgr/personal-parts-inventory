using System.Text.Json.Serialization;
using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <summary>What a user enters to start a run.</summary>
public sealed record AssemblyRunInput
{
    public Guid ProjectId { get; init; }

    /// <summary>How many boards to build.</summary>
    public int? Boards { get; init; }

    /// <summary>The steps in mount order.</summary>
    public IReadOnlyList<AssemblyStepInput?>? Steps { get; init; }
}

public sealed record AssemblyStepInput
{
    [JsonConverter(typeof(JsonStringEnumConverter<AssemblySession>))]
    public AssemblySession? Session { get; init; }
    public Guid? PartId { get; init; }
    public string? References { get; init; }
    public string? Value { get; init; }

    /// <summary>How many pieces go on each board.</summary>
    public int? Quantity { get; init; }
}

/// <summary>Steps on boards to mark as placed, or as not placed.</summary>
public sealed record PlacementsInput(IReadOnlyList<PlacementInput>? Placements);

public sealed record PlacementInput(Guid StepId, int Board);

/// <summary>The substitute to use for a step from now on.</summary>
public sealed record StepPartInput(Guid PartId);

/// <summary>Every step of the run, in the new mount order.</summary>
public sealed record MountOrderInput(IReadOnlyList<MountOrderStepInput>? Steps);

public sealed record MountOrderStepInput(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AssemblySession>))]
        AssemblySession? Session
);

public sealed record BoardStatusInput(
    [property: JsonConverter(typeof(JsonStringEnumConverter<BoardStatus>))] BoardStatus? Status
);

public sealed record DrawingInput(string? Data);
