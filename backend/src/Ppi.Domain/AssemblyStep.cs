using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// All pieces of one part that go on a board in the same phase. It keeps its own copy of what
/// the project said when the run started, so that changing the project doesn't change the run.
/// </summary>
public sealed class AssemblyStep
{
    private readonly List<AssemblyPlacement> _placements = [];

    // For EF Core.
    private AssemblyStep() { }

    public Guid Id { get; private set; }
    public Guid RunId { get; private set; }
    public Guid PhaseId { get; private set; }

    /// <summary>The place in the mount order.</summary>
    public int Position { get; private set; }

    /// <summary>The part to take from the inventory next. Null if the project had none, or it was deleted.</summary>
    public Guid? PartId { get; private set; }
    public Part? Part { get; private set; }

    /// <summary>What the step was called when the run started.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>Where the pieces go, such as "C1, C2".</summary>
    public string? References { get; private set; }
    public string? Value { get; private set; }

    /// <summary>How many pieces go on each board.</summary>
    public int Quantity { get; private set; }
    public IReadOnlyCollection<AssemblyPlacement> Placements => _placements.AsReadOnly();

    internal static ErrorOr<AssemblyStep> Create(
        Guid runId,
        AssemblyStepDetails details,
        IReadOnlyList<AssemblyPhase> phases,
        int position
    )
    {
        var references = Text.Clean(details.References);
        var value = Text.Clean(details.Value);
        var name = details.Part?.Name ?? value ?? references;

        List<Error> errors = [];
        if (name is null)
        {
            errors.Add(ProjectErrors.LineEmpty);
        }

        var phase =
            details.Phase is { } index && index >= 0 && index < phases.Count ? phases[index] : null;
        if (phase is null)
        {
            errors.Add(AssemblyErrors.PhaseUnknown);
        }
        else if (phase.Kind == PhaseKind.Test)
        {
            errors.Add(AssemblyErrors.PhaseTakesNoSteps);
        }

        if (details.Quantity is null or < 1 or > ProjectLimits.Quantity)
        {
            errors.Add(ProjectErrors.LineQuantityOutOfRange);
        }

        Text.CheckLength(
            errors,
            references,
            ProjectLimits.References,
            "AssemblyStep.References",
            "list of references"
        );
        Text.CheckLength(errors, value, ProjectLimits.LineText, "AssemblyStep.Value", "value");
        if (errors.Count > 0)
        {
            return errors;
        }

        return new AssemblyStep
        {
            Id = Guid.CreateVersion7(),
            RunId = runId,
            PhaseId = phase!.Id,
            Position = position,
            PartId = details.Part?.Id,
            Part = details.Part,
            // References can be longer than a name.
            Name = name!.Length <= ProjectLimits.LineText ? name : name[..ProjectLimits.LineText],
            References = references,
            Value = value,
            Quantity = details.Quantity!.Value,
        };
    }

    public bool IsPlacedOn(int board) => _placements.Any(p => p.Board == board);

    internal void Place(int board, DateTimeOffset now)
    {
        if (!IsPlacedOn(board))
        {
            var taken = Part?.Take(Quantity, now) ?? 0;
            _placements.Add(AssemblyPlacement.Create(Id, board, Part, taken));
        }
    }

    internal void Unplace(int board, DateTimeOffset now)
    {
        if (_placements.Find(p => p.Board == board) is { } placement)
        {
            placement.Part?.PutBack(placement.Taken, placement.Cost, now);
            _placements.Remove(placement);
        }
    }

    /// <summary>Uses a substitute from now on. Boards that are done keep the part that they got.</summary>
    internal ErrorOr<Updated> UsePart(Part part)
    {
        if (Part is null || Part.PoolId != part.PoolId)
        {
            return AssemblyErrors.NotASubstitute;
        }

        Part = part;
        PartId = part.Id;
        return Result.Updated;
    }

    internal void Move(Guid phaseId, int position)
    {
        PhaseId = phaseId;
        Position = position;
    }
}
