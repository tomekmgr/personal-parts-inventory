using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// A phase that new assembly runs start with. Runs get their own copy, so changing it later doesn't touch them.
/// </summary>
public sealed class DefaultPhase
{
    // For EF Core.
    private DefaultPhase() { }

    public string Name { get; private set; } = null!;
    public PhaseKind Kind { get; private set; }

    /// <summary>Checks one phase by itself. <see cref="CreateList"/> checks them together.</summary>
    internal static ErrorOr<DefaultPhase> Create(AssemblyPhaseDetails details)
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

        return new DefaultPhase { Name = name!, Kind = details.Kind!.Value };
    }

    /// <summary>Makes phases that a run could start with, in this order, or returns every rule that they break.</summary>
    internal static ErrorOr<List<DefaultPhase>> CreateList(
        IReadOnlyCollection<AssemblyPhaseDetails> phases
    )
    {
        if (phases.Count is < 1 or > AssemblyLimits.Phases)
        {
            return AssemblyErrors.PhasesOutOfRange;
        }

        var created = phases.Select(Create).ToList();
        var errors = created.SelectMany(p => p.ErrorsOrEmptyList).Distinct().ToList();
        if (errors.Count > 0)
        {
            return errors;
        }

        var list = created.Select(p => p.Value).ToList();
        if (list.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Count() < list.Count)
        {
            errors.Add(AssemblyErrors.PhaseNameRepeated);
        }

        if (list.All(p => p.Kind == PhaseKind.Test))
        {
            errors.Add(AssemblyErrors.OnlyTests);
        }

        return errors.Count > 0 ? errors : list;
    }
}
