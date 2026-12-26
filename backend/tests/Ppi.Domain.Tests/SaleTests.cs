namespace Ppi.Domain.Tests;

public sealed class SaleTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 1, 2);
    private static readonly SaleDetails Details = new(Today, 60m, "pln", 5m, " Ann ");

    private readonly Project _project = Project.Create("Weather station", null, Now).Value;

    [Fact]
    public void Takes_the_oldest_boards_first()
    {
        List<FinishedBoard> boards = [.. Boards(1, Today), .. Boards(2, Today.AddDays(-9))];

        var sale = Sale.Create(boards, 2, Details, Now).Value;

        Assert.Equal([true, false, false], boards.Select(b => b.IsInStock));
        Assert.All(sale.Boards, b => Assert.Equal(sale.Id, b.SaleId));
        Assert.Equal((_project.Id, "Weather station"), (sale.ProjectId, sale.ProjectName));
        Assert.Equal((120m, "PLN", 5m, "Ann"), (sale.Income, sale.Currency, sale.Fee, sale.Note));
        Assert.Equal(
            FinishedBoardErrors.NotInStock,
            boards[1].Leave(LeaveReason.Broken, Today, null, Now).FirstError
        );
    }

    [Fact]
    public void Returns_every_broken_rule_and_sells_nothing()
    {
        var boards = Boards(2, Today);

        var wrong = Sale.Create(boards, 3, new(Today.AddDays(5), null, null, -1m, null), Now);

        Assert.Equal(
            [
                "Sale.NotEnoughInStock",
                "Sale.DateOutOfRange",
                "Sale.PriceRequired",
                "Sale.FeeOutOfRange",
            ],
            wrong.Errors.Select(e => e.Code)
        );
        Assert.True(Sale.Create(boards, 0, Details, Now).IsError);
        Assert.All(boards, b => Assert.True(b.IsInStock));
    }

    private List<FinishedBoard> Boards(int quantity, DateOnly finishedOn) =>
        FinishedBoard.CreateByHand(_project, quantity, finishedOn, 20m, "PLN", Now).Value;
}
