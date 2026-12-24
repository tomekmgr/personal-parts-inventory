using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Building a number of boards of a project, step by step. Parts leave the stock when they are placed.
/// </summary>
public sealed class AssemblyRun
{
    private readonly List<AssemblyStep> _steps = [];
    private readonly List<AssemblyBoard> _boards = [];

    // For EF Core.
    private AssemblyRun() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Project Project { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<AssemblyStep> Steps => _steps.AsReadOnly();
    public IReadOnlyCollection<AssemblyBoard> Boards => _boards.AsReadOnly();

    /// <summary>
    /// Starts a run with the steps in mount order, or returns every rule that is broken.
    /// The boards come off the project's plan, because the run now asks for their parts.
    /// </summary>
    public static ErrorOr<AssemblyRun> Start(
        Project project,
        int? boards,
        IReadOnlyCollection<AssemblyStepDetails> steps,
        DateTimeOffset now
    )
    {
        List<Error> errors = [];
        if (boards is null or < 1 or > AssemblyLimits.Boards)
        {
            errors.Add(AssemblyErrors.BoardsOutOfRange);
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
        foreach (var details in steps)
        {
            var step = AssemblyStep.Create(run.Id, details, run._steps.Count);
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

        var (step, target) = found.Value;
        if (target.Status == BoardStatus.SetAside)
        {
            return AssemblyErrors.BoardSetAside;
        }

        step.Place(board, now);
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

        found.Value.Step.Unplace(board, now);
        return Result.Updated;
    }

    /// <summary>Takes a substitute out of stock for the boards on which a step is still open.</summary>
    public ErrorOr<Updated> UsePart(Guid stepId, Part part) =>
        _steps.Find(s => s.Id == stepId) is { } step
            ? step.UsePart(part)
            : AssemblyErrors.StepNotFound;

    public ErrorOr<Updated> MarkBoard(int board, BoardStatus? status)
    {
        if (status is not { } known || !Enum.IsDefined(known))
        {
            return AssemblyErrors.BoardStatusUnknown;
        }

        if (_boards.Find(b => b.Number == board) is not { } target)
        {
            return AssemblyErrors.BoardNotFound;
        }

        target.Mark(known);
        return Result.Updated;
    }

    /// <summary>Changes the mount order, and the session of each step. The list must hold every step.</summary>
    public ErrorOr<Updated> Arrange(IReadOnlyList<(Guid StepId, AssemblySession? Session)> order)
    {
        if (order.Any(o => o.Session is not { } session || !Enum.IsDefined(session)))
        {
            return AssemblyErrors.SessionUnknown;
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
            steps[order[i].StepId].Move(order[i].Session!.Value, i);
        }

        return Result.Updated;
    }

    /// <summary>How many pieces of each part the run still has to place. Boards set aside don't count.</summary>
    public Dictionary<Guid, long> RemainingParts()
    {
        var active = _boards
            .Where(b => b.Status != BoardStatus.SetAside)
            .Select(b => b.Number)
            .ToHashSet();
        return _steps
            .Where(s => s.PartId is not null)
            .GroupBy(s => s.PartId!.Value)
            .ToDictionary(
                g => g.Key,
                g =>
                    g.Sum(s =>
                        (long)s.Quantity
                        * (active.Count - s.Placements.Count(p => active.Contains(p.Board)))
                    )
            );
    }

    private ErrorOr<(AssemblyStep Step, AssemblyBoard Board)> Find(Guid stepId, int board)
    {
        if (_steps.Find(s => s.Id == stepId) is not { } step)
        {
            return AssemblyErrors.StepNotFound;
        }

        return _boards.Find(b => b.Number == board) is { } target
            ? (step, target)
            : AssemblyErrors.BoardNotFound;
    }
}
