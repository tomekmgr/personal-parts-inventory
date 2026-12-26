using ErrorOr;

namespace Ppi.Domain;

/// <summary>One part of the work on every board of a run, such as the top side, a test or packaging.</summary>
public sealed class AssemblyPhase
{
    private readonly List<AssemblyCheck> _checks = [];

    // For EF Core.
    private AssemblyPhase() { }

    public Guid Id { get; private set; }
    public Guid RunId { get; private set; }
    public string Name { get; private set; } = null!;
    public PhaseKind Kind { get; private set; }

    /// <summary>The place in the order of the phases.</summary>
    public int Position { get; private set; }

    /// <summary>One for each board that was tested, or on which the work is marked as done.</summary>
    public IReadOnlyCollection<AssemblyCheck> Checks => _checks.AsReadOnly();

    internal static ErrorOr<AssemblyPhase> Create(
        Guid runId,
        AssemblyPhaseDetails details,
        int position
    )
    {
        var name = Text.Clean(details.Name);
        List<Error> errors = [];
        if (name is null)
        {
            errors.Add(AssemblyErrors.PhaseNameRequired);
        }

        if (details.Kind is not { } kind || !Enum.IsDefined(kind))
        {
            errors.Add(AssemblyErrors.PhaseKindUnknown);
        }

        Text.CheckLength(
            errors,
            name,
            AssemblyLimits.PhaseName,
            "AssemblyPhase.Name",
            "name of a phase"
        );
        if (errors.Count > 0)
        {
            return errors;
        }

        return new AssemblyPhase
        {
            Id = Guid.CreateVersion7(),
            RunId = runId,
            Name = name!,
            Kind = details.Kind!.Value,
            Position = position,
        };
    }

    public bool HasFailed(int board) => _checks.Any(c => c.Board == board && !c.Passed);

    public bool HasPassed(int board) => _checks.Any(c => c.Board == board && c.Passed);

    /// <summary>Records the result for a board, or removes it if there is none.</summary>
    internal ErrorOr<Updated> Check(int board, bool? passed, DateTimeOffset now)
    {
        if (Kind is not (PhaseKind.Test or PhaseKind.Other))
        {
            return AssemblyErrors.PhaseHasNoCheck;
        }

        if (Kind != PhaseKind.Test && passed == false)
        {
            return AssemblyErrors.OnlyTestsFail;
        }

        var check = _checks.Find(c => c.Board == board);
        if (passed is { } result)
        {
            if (check is null)
            {
                check = AssemblyCheck.Create(Id, board);
                _checks.Add(check);
            }

            check.Record(result, now);
        }
        else if (check is not null)
        {
            _checks.Remove(check);
        }

        return Result.Updated;
    }
}
