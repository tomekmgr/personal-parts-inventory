using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Building a number of boards of a project, step by step. Parts leave the stock when they are placed.
/// </summary>
public sealed class AssemblyRun
{
    private readonly List<AssemblyPhase> _phases = [];
    private readonly List<AssemblyStep> _steps = [];
    private readonly List<AssemblyBoard> _boards = [];

    // For EF Core.
    private AssemblyRun() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Project Project { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<AssemblyPhase> Phases => _phases.AsReadOnly();
    public IReadOnlyCollection<AssemblyStep> Steps => _steps.AsReadOnly();
    public IReadOnlyCollection<AssemblyBoard> Boards => _boards.AsReadOnly();

    /// <summary>
    /// Starts a run with the phases in their order and the steps in mount order, or returns every rule that is broken.
    /// The boards come off the project's plan, because the run now asks for their parts.
    /// </summary>
    public static ErrorOr<AssemblyRun> Start(
        Project project,
        int? boards,
        IReadOnlyCollection<AssemblyPhaseDetails> phases,
        IReadOnlyCollection<AssemblyStepDetails> steps,
        DateTimeOffset now
    )
    {
        List<Error> errors = [];
        if (boards is null or < 1 or > AssemblyLimits.Boards)
        {
            errors.Add(AssemblyErrors.BoardsOutOfRange);
        }

        if (phases.Count is < 1 or > AssemblyLimits.Phases)
        {
            errors.Add(AssemblyErrors.PhasesOutOfRange);
        }

        if (steps.Count is < 1 or > AssemblyLimits.Steps)
        {
            errors.Add(AssemblyErrors.StepsOutOfRange);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        var run = new AssemblyRun
        {
            Id = Guid.CreateVersion7(),
            ProjectId = project.Id,
            Project = project,
            CreatedAt = now,
        };
        foreach (var details in phases)
        {
            var phase = AssemblyPhase.Create(run.Id, details, run._phases.Count);
            if (phase.IsError)
            {
                errors.AddRange(phase.Errors);
            }
            else
            {
                run._phases.Add(phase.Value);
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        if (
            run._phases.DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Count()
            < run._phases.Count
        )
        {
            errors.Add(AssemblyErrors.PhaseNameRepeated);
        }

        foreach (var details in steps)
        {
            var step = AssemblyStep.Create(run.Id, details, run._phases, run._steps.Count);
            if (step.IsError)
            {
                errors.AddRange(step.Errors);
            }
            else
            {
                run._steps.Add(step.Value);
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        run._boards.AddRange(
            Enumerable.Range(1, boards!.Value).Select(n => AssemblyBoard.Create(run.Id, n))
        );
        project.TakeFromPlan(boards.Value, now);
        return run;
    }

    /// <summary>Takes a step's pieces out of stock for one board. Does nothing if it is done already.</summary>
    public ErrorOr<Updated> Place(Guid stepId, int board, DateTimeOffset now)
    {
        var found = Find(stepId, board);
        if (found.IsError)
        {
            return found.Errors;
        }

        if (IsSetAside(board))
        {
            return AssemblyErrors.BoardSetAside;
        }

        found.Value.Place(board, now);
        return Result.Updated;
    }

    /// <summary>Undoes <see cref="Place"/>, and puts back what it took.</summary>
    public ErrorOr<Updated> Unplace(Guid stepId, int board, DateTimeOffset now)
    {
        var found = Find(stepId, board);
        if (found.IsError)
        {
            return found.Errors;
        }

        found.Value.Unplace(board, now);
        return Result.Updated;
    }

    /// <summary>Takes a substitute out of stock for the boards on which a step is still open.</summary>
    public ErrorOr<Updated> UsePart(Guid stepId, Part part) =>
        _steps.Find(s => s.Id == stepId) is { } step
            ? step.UsePart(part)
            : AssemblyErrors.StepNotFound;

    /// <summary>Whether a test failed. The board gets no more parts.</summary>
    public bool IsSetAside(int board) => _phases.Any(p => p.HasFailed(board));

    /// <summary>
    /// When a board was set aside. Null if it wasn't. Tests from before the app kept their time count from
    /// the start of the run.
    /// </summary>
    public DateTimeOffset? SetAsideAt(int board) =>
        _phases
            .SelectMany(p => p.Checks)
            .Where(c => c.Board == board && !c.Passed)
            .Select(c => (DateTimeOffset?)(c.CheckedAt ?? CreatedAt))
            .Min();

    /// <summary>Whether every phase is done on a board.</summary>
    public bool IsFinished(int board) => _phases.All(p => IsDone(p, board));

    /// <summary>The numbers of the boards on which every phase is done.</summary>
    public IReadOnlyList<int> FinishedBoards() =>
        [.. _boards.Select(b => b.Number).Where(IsFinished).Order()];

    /// <summary>
    /// A test is done when the board passed it. Other phases are done when their parts are placed. Without
    /// parts, there is nothing to do on a side of the board, and the user marks any other work as done.
    /// </summary>
    private bool IsDone(AssemblyPhase phase, int board)
    {
        if (phase.Kind == PhaseKind.Test)
        {
            return phase.HasPassed(board);
        }

        var steps = _steps.Where(s => s.PhaseId == phase.Id).ToList();
        return steps.Count > 0
            ? steps.TrueForAll(s => s.IsPlacedOn(board))
            : phase.Kind != PhaseKind.Other || phase.HasPassed(board);
    }

    /// <summary>Records the result of a test, or that the work of a phase without parts is done.</summary>
    /// <param name="passed">False sets the board aside. Null removes the result.</param>
    public ErrorOr<Updated> Check(Guid phaseId, int board, bool? passed, DateTimeOffset now)
    {
        if (_phases.Find(p => p.Id == phaseId) is not { } phase)
        {
            return AssemblyErrors.PhaseNotFound;
        }

        if (_boards.TrueForAll(b => b.Number != board))
        {
            return AssemblyErrors.BoardNotFound;
        }

        // The test that set it aside can still pass, after a repair.
        if (passed is not null && _phases.Any(p => p != phase && p.HasFailed(board)))
        {
            return AssemblyErrors.BoardSetAside;
        }

        return phase.Check(board, passed, now);
    }

    /// <summary>Changes the mount order, and the phase of each step. The list must hold every step.</summary>
    public ErrorOr<Updated> Arrange(IReadOnlyList<(Guid StepId, Guid PhaseId)> order)
    {
        var phases = _phases.ToDictionary(p => p.Id, p => p.Kind);
        if (order.Any(o => !phases.ContainsKey(o.PhaseId)))
        {
            return AssemblyErrors.PhaseUnknown;
        }

        if (order.Any(o => phases[o.PhaseId] == PhaseKind.Test))
        {
            return AssemblyErrors.PhaseTakesNoSteps;
        }

        if (
            order.Count != _steps.Count
            || !order.Select(o => o.StepId).ToHashSet().SetEquals(_steps.Select(s => s.Id))
        )
        {
            return AssemblyErrors.StepsDontMatch;
        }

        var steps = _steps.ToDictionary(s => s.Id);
        for (var i = 0; i < order.Count; i++)
        {
            steps[order[i].StepId].Move(order[i].PhaseId, i);
        }

        return Result.Updated;
    }

    /// <summary>
    /// Replaces the phases, in their new order, or changes nothing and returns every rule that is broken.
    /// A phase that isn't in the list goes away with its checks, so boards that failed it get parts again.
    /// Its steps move to the phase that takes them, and keep what was placed.
    /// </summary>
    public ErrorOr<Updated> ChangePhases(IReadOnlyList<PhaseChange> changes)
    {
        var current = _phases.ToDictionary(p => p.Id);
        var kept = changes.Select(c => c.Id).OfType<Guid>().ToList();
        if (kept.Exists(id => !current.ContainsKey(id)) || kept.Distinct().Count() < kept.Count)
        {
            return AssemblyErrors.PhasesDontMatch;
        }

        var details = changes
            .Select(c => new AssemblyPhaseDetails(
                c.Name,
                c.Id is { } id ? current[id].Kind : c.Kind
            ))
            .ToList();
        var wanted = DefaultPhase.CreateList(details);
        if (wanted.IsError)
        {
            return wanted.Errors;
        }

        var targets = new Dictionary<Guid, int>();
        for (var i = 0; i < changes.Count; i++)
        {
            foreach (var removed in changes[i].TakesStepsOf)
            {
                if (kept.Contains(removed) || !targets.TryAdd(removed, i))
                {
                    return AssemblyErrors.PhasesDontMatch;
                }

                if (wanted.Value[i].Kind == PhaseKind.Test)
                {
                    return AssemblyErrors.PhaseTakesNoSteps;
                }
            }
        }

        if (_steps.Exists(s => !kept.Contains(s.PhaseId) && !targets.ContainsKey(s.PhaseId)))
        {
            return AssemblyErrors.StepsWithoutPhase;
        }

        List<AssemblyPhase> phases = [];
        for (var i = 0; i < changes.Count; i++)
        {
            if (changes[i].Id is { } id)
            {
                current[id].Change(wanted.Value[i].Name, i);
                phases.Add(current[id]);
            }
            else
            {
                // It follows the same rules as the list that was checked above.
                phases.Add(AssemblyPhase.Create(Id, details[i], i).Value);
            }
        }

        var position = 0;
        foreach (
            var step in _steps
                .OrderBy(s => targets.ContainsKey(s.PhaseId))
                .ThenBy(s => s.Position)
                .ToList()
        )
        {
            step.Move(
                targets.TryGetValue(step.PhaseId, out var target)
                    ? phases[target].Id
                    : step.PhaseId,
                position++
            );
        }

        _phases.RemoveAll(p => !kept.Contains(p.Id));
        _phases.AddRange(phases.Where(p => !current.ContainsKey(p.Id)));
        return Result.Updated;
    }

    /// <summary>
    /// Follows a part that was itemized just now. Boards that are done used it whole. Open ones need what
    /// the project says now, or a whole one if the project doesn't use the part any more.
    /// </summary>
    /// <param name="unitsEach">What each piece takes, as far as the project says.</param>
    public void Itemize(Part part, int? unitsEach) =>
        _steps.ForEach(s => s.Itemize(part, unitsEach ?? part.PackSize));

    /// <summary>The pieces of each part that the run still has to place. Boards set aside don't count.</summary>
    public ILookup<Guid, Cut> RemainingParts()
    {
        var active = _boards.Select(b => b.Number).Where(n => !IsSetAside(n)).ToHashSet();
        return _steps
            .Where(s => s.PartId is not null)
            .ToLookup(
                s => s.PartId!.Value,
                s => new Cut(
                    s.UnitsEach,
                    (long)s.Quantity
                        * (active.Count - s.Placements.Count(p => active.Contains(p.Board)))
                )
            );
    }

    private ErrorOr<AssemblyStep> Find(Guid stepId, int board)
    {
        if (_steps.Find(s => s.Id == stepId) is not { } step)
        {
            return AssemblyErrors.StepNotFound;
        }

        return _boards.Exists(b => b.Number == board) ? step : AssemblyErrors.BoardNotFound;
    }
}
