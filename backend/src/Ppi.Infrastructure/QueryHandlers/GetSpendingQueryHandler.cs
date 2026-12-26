using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Application.Spending;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetSpendingQueryHandler(PpiDbContext db, TimeProvider clock)
    : IQueryHandler<GetSpendingQuery, SpendingDto>
{
    public async Task<ErrorOr<SpendingDto>> HandleAsync(
        GetSpendingQuery query,
        CancellationToken ct
    )
    {
        var years = await db
            .Purchases.Select(p => p.BoughtOn.Year)
            .Union(db.Expenses.Select(e => e.Date.Year))
            .OrderByDescending(year => year)
            .ToListAsync(ct);
        var year = query.Year ?? (years.Count > 0 ? years[0] : clock.GetUtcNow().Year);

        var purchases = await db
            .Purchases.Where(p => p.BoughtOn.Year == year)
            .Select(p => new SpendingEntryDto(
                p.Id,
                p.BoughtOn,
                db.Parts.Where(part => part.Id == p.PartId)
                    .Select(part => part.Name)
                    .FirstOrDefault()
                    ?? p.PartName,
                p.PaidQuantity * p.UnitPrice,
                p.Currency,
                new PurchasedPiecesDto(p.PartId, p.PaidQuantity, p.UnitPrice)
            ))
            .ToListAsync(ct);
        var expenses = await db
            .Expenses.Where(e => e.Date.Year == year)
            .Select(e => new SpendingEntryDto(e.Id, e.Date, e.Name, e.Amount, e.Currency, null))
            .ToListAsync(ct);

        List<SpendingEntryDto> entries =
        [
            .. purchases
                .Concat(expenses)
                .OrderByDescending(e => e.Date)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Id),
        ];
        return new SpendingDto(
            years,
            year,
            [
                .. entries
                    .GroupBy(e => e.Currency)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new MoneyDto(g.Sum(e => e.Amount), g.Key)),
            ],
            entries
        );
    }
}
