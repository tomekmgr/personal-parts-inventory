using ErrorOr;

namespace Ppi.Domain;

/// <summary>The phases that the first run of a project starts with, if the project has none of its own.</summary>
public sealed class PhaseSettings
{
    /// <summary>There is only one row, because the app has one user.</summary>
    public const int OnlyId = 1;

    private readonly List<DefaultPhase> _phases = [];

    // For EF Core.
    private PhaseSettings() { }

    public int Id { get; private set; } = OnlyId;

    /// <summary>In the order of the work. Never empty.</summary>
    public IReadOnlyCollection<DefaultPhase> Phases => _phases.AsReadOnly();

    /// <summary>What counts until the user chooses.</summary>
    public static PhaseSettings CreateDefault()
    {
        var settings = new PhaseSettings();
        settings.Update([
            new("Top side", PhaseKind.Top),
            new("Test", PhaseKind.Test),
            new("Bottom side", PhaseKind.Bottom),
        ]);
        return settings;
    }

    /// <summary>Replaces the phases, or changes nothing and returns every rule that they break.</summary>
    public ErrorOr<Updated> Update(IReadOnlyCollection<AssemblyPhaseDetails> phases)
    {
        var created = DefaultPhase.CreateList(phases);
        if (created.IsError)
        {
            return created.Errors;
        }

        _phases.Clear();
        _phases.AddRange(created.Value);
        return Result.Updated;
    }
}
