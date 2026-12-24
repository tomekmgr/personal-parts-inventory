namespace Ppi.Domain.Tests;

public sealed class AssemblyRunTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Project _project = Project.Create("Weather station", null, Now).Value;
    private readonly Part _capacitor = Part.Create(new("Capacitor", 5), Now).Value;

    private AssemblyRun Start(int boards = 3) =>
        AssemblyRun
            .Start(
                _project,
                boards,
                [
                    new(AssemblySession.Top, 2, _capacitor, "C1, C2"),
                    new(AssemblySession.Bottom, 1, _capacitor, "C3"),
                    new(AssemblySession.Bottom, 1, References: "J1"),
                ],
                Now
            )
            .Value;

    private static Guid StepOf(AssemblyRun run, string references) =>
        run.Steps.Single(s => s.References == references).Id;

    [Fact]
    public void Start_takes_the_boards_off_the_plan_but_no_stock()
    {
        _project.Plan(5, Now);

        var run = Start(boards: 3);

        Assert.Equal(2, _project.PlannedQuantity);
        Assert.Equal(5, _capacitor.QuantityInStock);
        Assert.Equal([1, 2, 3], run.Boards.Select(b => b.Number));
        Assert.Equal(["Capacitor", "Capacitor", "J1"], run.Steps.Select(s => s.Name));
        Assert.Equal(9, run.RemainingParts()[_capacitor.Id]);
    }

    [Fact]
    public void Start_returns_every_broken_rule_and_keeps_the_plan()
    {
        _project.Plan(5, Now);

        var empty = AssemblyRun.Start(_project, 0, [], Now);
        var wrong = AssemblyRun.Start(_project, 1, [new(null, 0)], Now);

        Assert.Equal(
            [AssemblyErrors.BoardsOutOfRange, AssemblyErrors.StepsOutOfRange],
            empty.Errors
        );
        Assert.Equal(
            [
                ProjectErrors.LineEmpty,
                AssemblyErrors.SessionUnknown,
                ProjectErrors.LineQuantityOutOfRange,
            ],
            wrong.Errors
        );
        Assert.Equal(5, _project.PlannedQuantity);
    }

    [Fact]
    public void Place_takes_parts_once_and_Unplace_puts_them_back()
    {
        var run = Start();
        var step = StepOf(run, "C1, C2");

        run.Place(step, 1, Now);
        run.Place(step, 1, Now);
        Assert.Equal(3, _capacitor.QuantityInStock);
        Assert.Equal(7, run.RemainingParts()[_capacitor.Id]);

        run.Unplace(step, 1, Now);
        run.Unplace(step, 1, Now);
        Assert.Equal(5, _capacitor.QuantityInStock);
        Assert.False(_capacitor.NeedsCount);
    }

    [Fact]
    public void Placing_more_than_the_stock_says_asks_for_a_count()
    {
        var run = Start();
        var step = StepOf(run, "C1, C2");
        for (var board = 1; board <= 3; board++)
        {
            Assert.False(run.Place(step, board, Now).IsError);
        }

        Assert.Equal(0, _capacitor.QuantityInStock);
        Assert.True(_capacitor.NeedsCount);

        // Only the one piece that came out of stock goes back.
        run.Unplace(step, 3, Now);
        Assert.Equal(1, _capacitor.QuantityInStock);

        _capacitor.Update(new("Capacitor", 7), Now);
        Assert.False(_capacitor.NeedsCount);
    }

    [Fact]
    public void A_board_set_aside_gets_no_more_parts()
    {
        var run = Start();
        run.Place(StepOf(run, "C1, C2"), 2, Now);

        run.MarkBoard(2, BoardStatus.SetAside);

        Assert.Equal(AssemblyErrors.BoardSetAside, run.Place(StepOf(run, "C3"), 2, Now).FirstError);
        Assert.Equal(6, run.RemainingParts()[_capacitor.Id]);
        run.MarkBoard(2, BoardStatus.Works);
        Assert.False(run.Place(StepOf(run, "C3"), 2, Now).IsError);
    }

    [Fact]
    public void Arrange_needs_every_step_once()
    {
        var run = Start();
        var (first, second, third) = (StepOf(run, "C1, C2"), StepOf(run, "C3"), StepOf(run, "J1"));

        var wrong = run.Arrange([
            (first, AssemblySession.Top),
            (first, AssemblySession.Top),
            (third, AssemblySession.Top),
        ]);
        var right = run.Arrange([
            (third, AssemblySession.Top),
            (first, AssemblySession.Bottom),
            (second, AssemblySession.Bottom),
        ]);

        Assert.Equal(AssemblyErrors.StepsDontMatch, wrong.FirstError);
        Assert.False(right.IsError);
        Assert.Equal(
            ["J1", "C1, C2", "C3"],
            run.Steps.OrderBy(s => s.Position).Select(s => s.References)
        );
        Assert.Equal(AssemblySession.Top, run.Steps.Single(s => s.Id == third).Session);
    }

    [Fact]
    public void Unknown_steps_and_boards_are_refused()
    {
        var run = Start();

        Assert.Equal(AssemblyErrors.StepNotFound, run.Place(Guid.NewGuid(), 1, Now).FirstError);
        Assert.Equal(AssemblyErrors.BoardNotFound, run.Place(StepOf(run, "C3"), 4, Now).FirstError);
        Assert.Equal(AssemblyErrors.BoardNotFound, run.MarkBoard(0, BoardStatus.Works).FirstError);
    }

    [Fact]
    public void AdjustStock_does_not_go_below_zero()
    {
        Assert.False(_capacitor.AdjustStock(-5, Now).IsError);
        Assert.Equal(PartErrors.QuantityNegative, _capacitor.AdjustStock(-1, Now).FirstError);
        Assert.Equal(0, _capacitor.QuantityInStock);
    }

    [Fact]
    public void A_substitute_is_used_for_the_boards_that_are_still_open()
    {
        var substitute = Part.Create(new("Other capacitor", 10), Now).Value;
        var run = Start();
        var step = StepOf(run, "C1, C2");
        Assert.Equal(AssemblyErrors.NotASubstitute, run.UsePart(step, substitute).FirstError);
        _capacitor.AddSubstitute(substitute);
        run.Place(step, 1, Now);

        Assert.False(run.UsePart(step, substitute).IsError);
        run.Place(step, 2, Now);
        Assert.Equal((3, 8), (_capacitor.QuantityInStock, substitute.QuantityInStock));

        // Each board gives back what it got.
        run.Unplace(step, 1, Now);
        run.Unplace(step, 2, Now);
        Assert.Equal((5, 10), (_capacitor.QuantityInStock, substitute.QuantityInStock));

        Assert.Equal(
            AssemblyErrors.NotASubstitute,
            run.UsePart(StepOf(run, "J1"), substitute).FirstError
        );
        Assert.Equal(
            AssemblyErrors.StepNotFound,
            run.UsePart(Guid.NewGuid(), substitute).FirstError
        );
    }
}
