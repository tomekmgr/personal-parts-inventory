using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// One finished board in stock. What it cost never changes, so later prices don't change its value.
/// It stays when its run or its project is deleted.
/// </summary>
public sealed class FinishedBoard
{
    private readonly List<FinishedBoardCost> _costs = [];

    // For EF Core.
    private FinishedBoard() { }

    public Guid Id { get; private set; }

    /// <summary>Null after the project was deleted.</summary>
    public Guid? ProjectId { get; private set; }

    /// <summary>What the project was called when the board was finished.</summary>
    public string ProjectName { get; private set; } = null!;

    /// <summary>The run that built it. Null if the user added it by hand, or after the run was deleted.</summary>
    public Guid? RunId { get; private set; }

    /// <summary>Its number in the run. Null if the user added it by hand.</summary>
    public int? BoardNumber { get; private set; }
    public DateOnly FinishedOn { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }

    /// <summary>What its parts and fixed costs were together, for each currency.</summary>
    public IReadOnlyCollection<FinishedBoardCost> Costs => _costs.AsReadOnly();

    /// <summary>Whether some of the cost was estimated.</summary>
    public bool CostIsEstimated { get; private set; }

    /// <summary>How many of its steps had parts without a known price. The costs leave them out.</summary>
    public int WithoutPrice { get; private set; }

    /// <summary>When it left the stock without a sale. Null while it is in stock.</summary>
    public DateOnly? LeftOn { get; private set; }
    public LeaveReason? LeftFor { get; private set; }
    public string? LeaveNote { get; private set; }

    /// <summary>The sale that it is part of. Null if it wasn't sold.</summary>
    public Guid? SaleId { get; private set; }

    public bool IsInStock => LeftOn is null && SaleId is null;

    /// <summary>Puts a finished board of a run in stock, at the cost of its parts and today's fixed costs.</summary>
    public static ErrorOr<FinishedBoard> CreateFromRun(
        AssemblyRun run,
        int board,
        DateTimeOffset now
    )
    {
        if (!run.IsFinished(board))
        {
            return FinishedBoardErrors.NotFinished;
        }

        var placed = run
            .Steps.SelectMany(s =>
                s.Placements.Where(p => p.Board == board).Select(p => (s.Quantity, p.Cost))
            )
            .ToList();
        var finished = Create(run.Project, Today(now), now);
        finished.RunId = run.Id;
        finished.BoardNumber = board;
        finished.CostIsEstimated = placed.Exists(p => p.Cost is { IsEstimated: true });
        finished.WithoutPrice = placed.Count(p => p.Cost is null);
        finished._costs.AddRange(
            placed
                .Where(p => p.Cost is not null)
                .Select(p => new Price(p.Quantity * p.Cost!.Amount, p.Cost.Currency))
                .Concat(run.Project.FixedCosts.Select(c => new Price(c.Amount, c.Currency)))
                .GroupBy(p => p.Currency)
                .Select(g => new FinishedBoardCost(g.Sum(p => p.Amount), g.Key))
        );
        return finished;
    }

    /// <summary>Puts boards in stock that weren't built in a run, or returns every rule that the values break.</summary>
    /// <param name="cost">What one board cost. Null if the user doesn't know.</param>
    public static ErrorOr<List<FinishedBoard>> CreateByHand(
        Project project,
        int? quantity,
        DateOnly? finishedOn,
        decimal? cost,
        string? currency,
        DateTimeOffset now
    )
    {
        List<Error> errors = [];
        if (quantity is null or < 1 or > AssemblyLimits.Boards)
        {
            errors.Add(FinishedBoardErrors.QuantityOutOfRange);
        }

        CheckDate(errors, finishedOn, now);
        var price = Price.Create(cost, currency);
        errors.AddRange(price.ErrorsOrEmptyList);
        if (errors.Count > 0)
        {
            return errors;
        }

        return Enumerable
            .Range(0, quantity!.Value)
            .Select(_ =>
            {
                var finished = Create(project, finishedOn!.Value, now);
                if (price.Value is { } known)
                {
                    finished._costs.Add(new(known.Amount, known.Currency));
                }
                else
                {
                    finished.WithoutPrice = 1;
                }

                return finished;
            })
            .ToList();
    }

    /// <summary>Takes the board out of stock without a sale.</summary>
    public ErrorOr<Updated> Leave(
        LeaveReason? reason,
        DateOnly? leftOn,
        string? note,
        DateTimeOffset now
    )
    {
        if (!IsInStock)
        {
            return FinishedBoardErrors.NotInStock;
        }

        var cleanNote = Text.Clean(note);
        List<Error> errors = [];
        if (reason is null || !Enum.IsDefined(reason.Value))
        {
            errors.Add(FinishedBoardErrors.ReasonRequired);
        }

        CheckDate(errors, leftOn, now);
        Text.CheckLength(errors, cleanNote, NoteLength, "FinishedBoard.Note", "note");
        if (errors.Count > 0)
        {
            return errors;
        }

        LeftFor = reason;
        LeftOn = leftOn;
        LeaveNote = cleanNote;
        return Result.Updated;
    }

    /// <summary>Undoes <see cref="Leave"/>.</summary>
    public void Return()
    {
        LeftFor = null;
        LeftOn = null;
        LeaveNote = null;
    }

    /// <summary>Takes the board out of stock as a part of a sale.</summary>
    internal void Sell(Sale sale) => SaleId = sale.Id;

    public const int NoteLength = 500;

    private static FinishedBoard Create(Project project, DateOnly finishedOn, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            ProjectId = project.Id,
            ProjectName = project.Name,
            FinishedOn = finishedOn,
            AddedAt = now,
        };

    private static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>Tomorrow is allowed, because the user can be in a time zone that is ahead.</summary>
    private static void CheckDate(List<Error> errors, DateOnly? date, DateTimeOffset now)
    {
        if (date is null || date.Value.Year < 2000 || date > Today(now).AddDays(1))
        {
            errors.Add(FinishedBoardErrors.DateOutOfRange);
        }
    }
}

/// <summary>What a finished board cost in one currency.</summary>
public sealed record FinishedBoardCost(decimal Amount, string Currency);

/// <summary>Why a finished board left the stock without a sale.</summary>
public enum LeaveReason
{
    GivenAway,
    OwnUse,
    Broken,
}
