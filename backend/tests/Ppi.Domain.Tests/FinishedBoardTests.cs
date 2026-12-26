namespace Ppi.Domain.Tests;

public sealed class FinishedBoardTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 1, 2);

    private readonly Project _project = Project.Create("Weather station", null, Now).Value;

    [Fact]
    public void A_board_of_a_run_keeps_what_it_cost()
    {
        var part = Part.Create(
            new("Capacitor", 50, AverageCost: 0.5m, CostCurrency: "PLN"),
            Now
        ).Value;
        var foreign = Part.Create(
            new("Sensor", 50, AverageCost: 2m, CostCurrency: "EUR"),
            Now
        ).Value;
        _project.SetPrices(null, null, [new("Cables", 5m, "PLN")], Now);
        var run = AssemblyRun
            .Start(
                _project,
                2,
                [new("Top side", PhaseKind.Top)],
                [new(0, 4, part), new(0, 1, foreign), new(0, 1, References: "Box")],
                Now
            )
            .Value;
        Assert.Equal(
            FinishedBoardErrors.NotFinished,
            FinishedBoard.CreateFromRun(run, 1, Now).FirstError
        );
        foreach (var step in run.Steps)
        {
            run.Place(step.Id, 1, Now);
        }

        Assert.Equal([1], run.FinishedBoards());
        var board = FinishedBoard.CreateFromRun(run, 1, Now).Value;
        part.CorrectCost(9m, "PLN", Now);
        _project.SetPrices(null, null, [], Now);

        Assert.Equal((run.Id, 1, Today), (board.RunId, board.BoardNumber, board.FinishedOn));
        // 4 x 0.50 and the cables. The box has no price.
        Assert.Equal([new(7m, "PLN"), new(2m, "EUR")], board.Costs);
        Assert.Equal((1, false), (board.WithoutPrice, board.CostIsEstimated));
    }

    [Fact]
    public void Leaves_the_stock_once_and_can_return()
    {
        var boards = FinishedBoard.CreateByHand(_project, 3, Today, 12.5m, "pln", Now).Value;
        Assert.Equal(3, boards.Count);
        var board = boards[0];
        Assert.Equal([new(12.5m, "PLN")], board.Costs);

        Assert.Equal(2, board.Leave(null, null, null, Now).Errors.Count);
        Assert.True(board.IsInStock);
        Assert.False(board.Leave(LeaveReason.GivenAway, Today, " Ann ", Now).IsError);
        Assert.Equal("Ann", board.LeaveNote);
        Assert.False(board.IsInStock);
        Assert.Equal(
            FinishedBoardErrors.NotInStock,
            board.Leave(LeaveReason.Broken, Today, null, Now).FirstError
        );

        board.Return();
        Assert.True(board.IsInStock);
        Assert.Null(board.LeaveNote);
    }

    [Fact]
    public void Adding_by_hand_returns_every_broken_rule()
    {
        var wrong = FinishedBoard.CreateByHand(_project, 0, Today.AddDays(5), 1m, null, Now);

        Assert.Equal(
            [
                "FinishedBoard.QuantityOutOfRange",
                "FinishedBoard.DateOutOfRange",
                "PartVendor.CurrencyRequired",
            ],
            wrong.Errors.Select(e => e.Code)
        );
        var free = FinishedBoard.CreateByHand(_project, 1, Today, null, null, Now).Value;
        Assert.Equal(1, free[0].WithoutPrice);
    }
}
