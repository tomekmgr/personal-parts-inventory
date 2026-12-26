using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;

namespace Ppi.Application.Sales;

/// <param name="Year">Null for the last year that has sales.</param>
public sealed record GetSalesQuery(int? Year) : IQuery<SalesDto>;

/// <summary>All sales of one year.</summary>
/// <param name="Years">The years that have sales, newest first.</param>
/// <param name="Boards">How many boards were sold.</param>
/// <param name="Income">What the buyers paid. One total for each currency, because the app doesn't convert.</param>
/// <param name="Cost">What the sold boards cost to build.</param>
/// <param name="Profit">The income without the fees and the cost.</param>
/// <param name="Entries">Newest first.</param>
public sealed record SalesDto(
    IReadOnlyList<int> Years,
    int Year,
    int Boards,
    IReadOnlyList<MoneyDto> Income,
    IReadOnlyList<MoneyDto> Fees,
    CostDto Cost,
    IReadOnlyList<MoneyDto> Profit,
    IReadOnlyList<SaleDto> Entries
)
{
    /// <param name="projectNames">What the projects are called now.</param>
    public static SalesDto From(
        IReadOnlyList<int> years,
        int year,
        IReadOnlyCollection<Sale> sales,
        IReadOnlyDictionary<Guid, string> projectNames
    ) =>
        new(
            years,
            year,
            sales.Sum(s => s.Boards.Count),
            SaleMoney.Total(sales.Select(SaleMoney.Income)),
            SaleMoney.FeesOf(sales),
            SaleMoney.CostOf(sales.SelectMany(s => s.Boards)),
            SaleMoney.ProfitOf(sales),
            [
                .. sales
                    .OrderByDescending(s => s.SoldOn)
                    .ThenByDescending(s => s.Id)
                    .Select(s =>
                        SaleDto.From(
                            s,
                            s.ProjectId is { } id ? projectNames.GetValueOrDefault(id) : null
                        )
                    ),
            ]
        );
}

/// <param name="ProjectId">Null if the project was deleted.</param>
/// <param name="Quantity">How many boards were sold.</param>
/// <param name="Fee">What the whole sale cost the seller.</param>
/// <param name="Cost">What the boards cost to build.</param>
/// <param name="Profit">What the buyer paid without the fee and the cost, for each currency.</param>
public sealed record SaleDto(
    Guid Id,
    Guid? ProjectId,
    string ProjectName,
    DateOnly SoldOn,
    int Quantity,
    decimal UnitPrice,
    string Currency,
    decimal Fee,
    string? Note,
    CostDto Cost,
    IReadOnlyList<MoneyDto> Profit
)
{
    /// <param name="projectName">What the project is called now. Null if it was deleted.</param>
    public static SaleDto From(Sale sale, string? projectName) =>
        new(
            sale.Id,
            sale.ProjectId,
            projectName ?? sale.ProjectName,
            sale.SoldOn,
            sale.Boards.Count,
            sale.UnitPrice,
            sale.Currency,
            sale.Fee,
            sale.Note,
            SaleMoney.CostOf(sale.Boards),
            SaleMoney.ProfitOf([sale])
        );
}

/// <summary>Adds up sales. The app doesn't convert between currencies, so each one has its own total.</summary>
internal static class SaleMoney
{
    public static MoneyDto Income(Sale sale) => new(sale.Income, sale.Currency);

    public static MoneyDto Minus(MoneyDto money) => money with { Amount = -money.Amount };

    public static IReadOnlyList<MoneyDto> FeesOf(IEnumerable<Sale> sales) =>
        Total(sales.Where(s => s.Fee > 0).Select(s => new MoneyDto(s.Fee, s.Currency)));

    public static CostDto Total(IReadOnlyList<CostDto> costs) =>
        new(
            Total(costs.SelectMany(c => c.Totals)),
            costs.Any(c => c.IsEstimated),
            costs.Sum(c => c.WithoutPrice)
        );

    public static IReadOnlyList<MoneyDto> Total(IEnumerable<MoneyDto> amounts) =>
        [
            .. amounts
                .GroupBy(m => m.Currency)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new MoneyDto(g.Sum(m => m.Amount), g.Key)),
        ];

    public static CostDto CostOf(IEnumerable<FinishedBoard> boards)
    {
        var all = boards.ToList();
        return new(
            Total(all.SelectMany(b => b.Costs).Select(c => new MoneyDto(c.Amount, c.Currency))),
            all.Exists(b => b.CostIsEstimated),
            all.Sum(b => b.WithoutPrice)
        );
    }

    public static IReadOnlyList<MoneyDto> ProfitOf(IReadOnlyCollection<Sale> sales) =>
        Total(
            sales
                .Select(s => new MoneyDto(s.Income - s.Fee, s.Currency))
                .Concat(
                    sales
                        .SelectMany(s => s.Boards)
                        .SelectMany(b => b.Costs)
                        .Select(c => new MoneyDto(-c.Amount, c.Currency))
                )
        );
}
