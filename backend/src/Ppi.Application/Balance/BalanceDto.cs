using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Application.Sales;
using Ppi.Domain;

namespace Ppi.Application.Balance;

public sealed record GetBalanceQuery : IQuery<BalanceDto>;

/// <summary>What came in, what was spent, and what is left on the shelf.</summary>
/// <param name="AllTime">Everything since the first entry.</param>
/// <param name="Years">Only the years in which something happened, newest first.</param>
/// <param name="Shelf">What everything that the user has now cost.</param>
public sealed record BalanceDto(
    BalancePeriodDto AllTime,
    IReadOnlyList<BalanceYearDto> Years,
    ShelfDto Shelf
)
{
    /// <param name="spending">What was paid for parts and everything else.</param>
    /// <param name="sales">All sales with their boards.</param>
    /// <param name="unsold">The finished boards that weren't sold, both in stock and gone.</param>
    /// <param name="parts">All parts with their vendors.</param>
    /// <param name="projectNames">What the projects are called now.</param>
    public static BalanceDto From(
        IReadOnlyCollection<SpentMoney> spending,
        IReadOnlyCollection<Sale> sales,
        IReadOnlyCollection<FinishedBoard> unsold,
        IReadOnlyCollection<AssemblyRun> runs,
        IReadOnlyCollection<Part> parts,
        IReadOnlyDictionary<Guid, string> projectNames
    )
    {
        var entries = spending
            .Select(s => new Entry(s.Date) { Spent = s.Money })
            .Concat(sales.Select(s => EntryOf(s, projectNames)))
            .Concat(unsold.Where(b => b.LeftOn is not null).Select(b => EntryOf(b, projectNames)))
            .Concat(runs.SelectMany(SetAside))
            .ToList();
        return new(
            BalancePeriodDto.From(entries),
            [
                .. entries
                    .GroupBy(e => e.Date.Year)
                    .OrderByDescending(year => year.Key)
                    .Select(year => new BalanceYearDto(
                        year.Key,
                        BalancePeriodDto.From([.. year]),
                        [
                            .. year.GroupBy(e => e.Date.Month)
                                .OrderByDescending(month => month.Key)
                                .Select(month => new BalanceMonthDto(
                                    month.Key,
                                    BalancePeriodDto.From([.. month])
                                )),
                        ]
                    )),
            ],
            ShelfDto.From(parts, unsold, runs)
        );
    }

    private static Entry EntryOf(Sale sale, IReadOnlyDictionary<Guid, string> names) =>
        new(sale.SoldOn)
        {
            Project = ProjectKey.Of(sale.ProjectId, sale.ProjectName, names),
            Sale = sale,
        };

    private static Entry EntryOf(FinishedBoard board, IReadOnlyDictionary<Guid, string> names)
    {
        var cost = SaleMoney.CostOf([board]);
        return new(board.LeftOn!.Value)
        {
            Project = ProjectKey.Of(board.ProjectId, board.ProjectName, names),
            // The user still has a board for own use, so it isn't lost.
            Lost = board.LeftFor is LeaveReason.OwnUse ? null : cost,
            OwnUse = board.LeftFor is LeaveReason.OwnUse ? cost : null,
        };
    }

    private static IEnumerable<Entry> SetAside(AssemblyRun run) =>
        from board in run.Boards
        let setAsideAt = run.SetAsideAt(board.Number)
        where setAsideAt is not null
        select new Entry(DateOnly.FromDateTime(setAsideAt.Value.UtcDateTime))
        {
            Project = new(run.ProjectId, run.Project.Name),
            Lost = CostDto.From(run.PlacedPieces(board.Number)),
        };
}

/// <summary>Money that was spent on one day.</summary>
public sealed record SpentMoney(DateOnly Date, MoneyDto Money);

public sealed record BalanceYearDto(
    int Year,
    BalancePeriodDto Total,
    IReadOnlyList<BalanceMonthDto> Months
);

/// <param name="Month">Counts from 1.</param>
public sealed record BalanceMonthDto(int Month, BalancePeriodDto Total);

/// <param name="Spent">What was paid for parts and everything else.</param>
/// <param name="Money">What the buyers paid without the fees and everything that was spent.</param>
/// <param name="Projects">The results of each project with sales or losses.</param>
public sealed record BalancePeriodDto(
    IReadOnlyList<MoneyDto> Spent,
    IReadOnlyList<MoneyDto> Money,
    SalesResultDto Sales,
    IReadOnlyList<ProjectResultDto> Projects
)
{
    internal static BalancePeriodDto From(IReadOnlyCollection<Entry> entries)
    {
        var spent = entries.Where(e => e.Spent is not null).Select(e => e.Spent!).ToList();
        return new(
            SaleMoney.Total(spent),
            SaleMoney.Total(
                entries
                    .Where(e => e.Sale is not null)
                    .Select(e => new MoneyDto(e.Sale!.Income - e.Sale.Fee, e.Sale.Currency))
                    .Concat(spent.Select(SaleMoney.Minus))
            ),
            SalesResultDto.From(entries),
            [
                .. entries
                    .Where(e => e.Project is not null)
                    .GroupBy(e => e.Project!)
                    .Where(g => g.Any(e => e.Sale is not null || e.Lost is not null))
                    .OrderBy(g => g.Key.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(g => g.Key.Id)
                    .Select(g => new ProjectResultDto(
                        g.Key.Id,
                        g.Key.Name,
                        SalesResultDto.From([.. g])
                    )),
            ]
        );
    }
}

/// <param name="Id">Null if the project was deleted.</param>
public sealed record ProjectResultDto(Guid? Id, string Name, SalesResultDto Sales);

/// <summary>What sales earned, whatever was spent on parts that are still there.</summary>
/// <param name="Boards">How many boards were sold.</param>
/// <param name="Income">What the buyers paid.</param>
/// <param name="Cost">What the sold boards cost to build.</param>
/// <param name="Lost">How many boards were set aside, given away or broken.</param>
/// <param name="Losses">What those cost.</param>
/// <param name="OwnUse">What the boards cost that the user keeps. The profit doesn't count them.</param>
/// <param name="Profit">The income without the fees, the cost and the losses.</param>
public sealed record SalesResultDto(
    int Boards,
    IReadOnlyList<MoneyDto> Income,
    IReadOnlyList<MoneyDto> Fees,
    CostDto Cost,
    int Lost,
    CostDto Losses,
    CostDto OwnUse,
    IReadOnlyList<MoneyDto> Profit
)
{
    internal static SalesResultDto From(IReadOnlyCollection<Entry> entries)
    {
        var sales = entries.Where(e => e.Sale is not null).Select(e => e.Sale!).ToList();
        var lost = entries.Where(e => e.Lost is not null).Select(e => e.Lost!).ToList();
        var losses = SaleMoney.Total(lost);
        return new(
            sales.Sum(s => s.Boards.Count),
            SaleMoney.Total(sales.Select(SaleMoney.Income)),
            SaleMoney.FeesOf(sales),
            SaleMoney.CostOf(sales.SelectMany(s => s.Boards)),
            lost.Count,
            losses,
            SaleMoney.Total([.. entries.Where(e => e.OwnUse is not null).Select(e => e.OwnUse!)]),
            SaleMoney.Total(SaleMoney.ProfitOf(sales).Concat(losses.Totals.Select(SaleMoney.Minus)))
        );
    }
}

/// <summary>What the things that the user has today cost.</summary>
/// <param name="Building">The parts on boards that aren't finished yet.</param>
/// <param name="Finished">The finished boards in stock.</param>
public sealed record ShelfDto(CostDto Total, CostDto Parts, CostDto Building, CostDto Finished)
{
    internal static ShelfDto From(
        IEnumerable<Part> parts,
        IEnumerable<FinishedBoard> unsold,
        IEnumerable<AssemblyRun> runs
    )
    {
        var stock = CostDto.From(
            parts
                .Where(p => p.QuantityInStock > 0)
                .Select(p => new PricedPieces(p.Id, p.QuantityInStock, p.Cost))
        );
        var building = CostDto.From(
            runs.SelectMany(r =>
                r.Boards.Where(b => !r.IsSetAside(b.Number) && !r.IsFinished(b.Number))
                    .SelectMany(b => r.PlacedPieces(b.Number))
            )
        );
        var finished = SaleMoney.CostOf(unsold.Where(b => b.IsInStock));
        return new(SaleMoney.Total([stock, building, finished]), stock, building, finished);
    }
}

/// <summary>Something that changes the balance on one day.</summary>
internal sealed record Entry(DateOnly Date)
{
    /// <summary>Null for spending, because parts can be for any project.</summary>
    public ProjectKey? Project { get; init; }
    public MoneyDto? Spent { get; init; }
    public Sale? Sale { get; init; }

    /// <summary>What a board cost that was lost.</summary>
    public CostDto? Lost { get; init; }

    /// <summary>What a board cost that the user keeps.</summary>
    public CostDto? OwnUse { get; init; }
}

/// <param name="Id">Null if the project was deleted.</param>
internal sealed record ProjectKey(Guid? Id, string Name)
{
    public static ProjectKey Of(Guid? id, string name, IReadOnlyDictionary<Guid, string> names) =>
        new(id, id is { } known ? names.GetValueOrDefault(known, name) : name);
}
