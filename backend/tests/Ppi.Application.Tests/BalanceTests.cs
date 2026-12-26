using Ppi.Application.Assembly;
using Ppi.Application.Balance;
using Ppi.Domain;

namespace Ppi.Application.Tests;

public sealed class BalanceTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 3, 2);

    private readonly Project _project = Project.Create("Altimeter", null, Now).Value;

    [Fact]
    public void Keeps_money_profit_and_the_shelf_apart()
    {
        // Parts for 50 boards at 45, and 5 of them sold at 120. The rest is still there.
        var boards = Boards(50, 45m);
        var sale = Sale.Create(boards, 5, new(Today, 120m, "PLN", 10m, null), Now).Value;

        var balance = Show(
            spending: [Spent(2025, 12, 2000m), Spent(2026, 1, 250m)],
            sales: [sale],
            unsold: [.. boards.Where(b => b.IsInStock)]
        );

        var all = balance.AllTime;
        Assert.Equal([Pln(2250m)], all.Spent);
        Assert.Equal([Pln(-1660m)], all.Money);
        Assert.Equal((5, 0), (all.Sales.Boards, all.Sales.Lost));
        Assert.Equal([Pln(600m)], all.Sales.Income);
        Assert.Equal([Pln(225m)], all.Sales.Cost.Totals);
        Assert.Equal([Pln(365m)], all.Sales.Profit);
        Assert.Equal([Pln(2025m)], balance.Shelf.Total.Totals);

        Assert.Equal([2026, 2025], balance.Years.Select(y => y.Year));
        Assert.Equal([Pln(340m)], balance.Years[0].Total.Money);
        Assert.Equal([3, 1], balance.Years[0].Months.Select(m => m.Month));
        Assert.Equal([Pln(590m)], balance.Years[0].Months[0].Total.Money);
        Assert.Empty(balance.Years[1].Total.Projects);
    }

    [Fact]
    public void Lost_boards_lower_the_profit_but_own_use_does_not()
    {
        var boards = Boards(3, 20m);
        boards[0].Leave(LeaveReason.Broken, Today, null, Now);
        boards[1].Leave(LeaveReason.OwnUse, Today, null, Now);

        Assert.Empty(Show(unsold: [boards[1]]).AllTime.Projects);
        var balance = Show(unsold: boards);

        var project = Assert.Single(balance.AllTime.Projects);
        Assert.Equal((_project.Id, "Altimeter 2"), (project.Id, project.Name));
        Assert.Equal((0, 1), (project.Sales.Boards, project.Sales.Lost));
        Assert.Equal([Pln(20m)], project.Sales.Losses.Totals);
        Assert.Equal([Pln(20m)], project.Sales.OwnUse.Totals);
        Assert.Equal([Pln(-20m)], project.Sales.Profit);
        // The money was spent when the parts were bought.
        Assert.Empty(balance.AllTime.Money);
        Assert.Equal([Pln(20m)], balance.Shelf.Finished.Totals);
    }

    [Fact]
    public void Counts_parts_in_boxes_and_on_boards()
    {
        var part = Part.Create(
            new("Capacitor", 10, AverageCost: 2m, CostCurrency: "PLN"),
            Now
        ).Value;
        var unknown = Part.Create(new("Sensor", 5), Now).Value;
        var run = AssemblyRun
            .Start(
                _project,
                3,
                [new("Top side", PhaseKind.Top), new("Test", PhaseKind.Test)],
                [new(0, 1, part)],
                Now
            )
            .Value;
        foreach (var board in new[] { 1, 2, 3 })
        {
            run.Place(run.Steps.Single().Id, board, Now);
        }

        var test = run.Phases.Single(p => p.Kind == PhaseKind.Test).Id;
        run.Check(test, 1, true, Now);
        run.Check(test, 2, false, Now.AddMonths(-1));

        var balance = Show(runs: [run], parts: [part, unknown]);

        Assert.Equal([Pln(14m)], balance.Shelf.Parts.Totals);
        Assert.Equal(1, balance.Shelf.Parts.WithoutPrice);
        // Board 1 is finished, and board 2 is lost.
        Assert.Equal([Pln(2m)], balance.Shelf.Building.Totals);
        Assert.Equal([Pln(16m)], balance.Shelf.Total.Totals);
        var lost = Assert.Single(Assert.Single(balance.Years).Months);
        Assert.Equal((2, 1), (lost.Month, lost.Total.Sales.Lost));
        Assert.Equal([Pln(-2m)], lost.Total.Sales.Profit);
    }

    private BalanceDto Show(
        IReadOnlyCollection<SpentMoney>? spending = null,
        IReadOnlyCollection<Sale>? sales = null,
        IReadOnlyCollection<FinishedBoard>? unsold = null,
        IReadOnlyCollection<AssemblyRun>? runs = null,
        IReadOnlyCollection<Part>? parts = null
    ) =>
        BalanceDto.From(
            spending ?? [],
            sales ?? [],
            unsold ?? [],
            runs ?? [],
            parts ?? [],
            // It was renamed since.
            new Dictionary<Guid, string> { [_project.Id] = "Altimeter 2" }
        );

    private List<FinishedBoard> Boards(int quantity, decimal cost) =>
        FinishedBoard.CreateByHand(_project, quantity, Today, cost, "PLN", Now).Value;

    private static SpentMoney Spent(int year, int month, decimal amount) =>
        new(new(year, month, 5), Pln(amount));

    private static MoneyDto Pln(decimal amount) => new(amount, "PLN");
}
