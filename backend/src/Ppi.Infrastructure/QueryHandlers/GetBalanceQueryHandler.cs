using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Application.Balance;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetBalanceQueryHandler(PpiDbContext db)
    : IQueryHandler<GetBalanceQuery, BalanceDto>
{
    public async Task<ErrorOr<BalanceDto>> HandleAsync(GetBalanceQuery query, CancellationToken ct)
    {
        // One snapshot for all reads, so a board can't be both in stock and sold.
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead,
            ct
        );
        var purchases = await db
            .Purchases.Select(p => new SpentMoney(
                p.BoughtOn,
                new MoneyDto(p.PaidQuantity * p.UnitPrice, p.Currency)
            ))
            .ToListAsync(ct);
        var expenses = await db
            .Expenses.Select(e => new SpentMoney(e.Date, new MoneyDto(e.Amount, e.Currency)))
            .ToListAsync(ct);
        var sales = await db.Sales.AsNoTracking().Include(s => s.Boards).ToListAsync(ct);
        var unsold = await db
            .FinishedBoards.AsNoTracking()
            .Where(b => b.SaleId == null)
            .ToListAsync(ct);
        var runs = await db
            .AssemblyRuns.AsNoTrackingWithIdentityResolution()
            .IncludeAll()
            .ToListAsync(ct);
        var parts = await db.Parts.AsNoTracking().Include(p => p.Vendors).ToListAsync(ct);
        var names = await db.Projects.ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        return BalanceDto.From([.. purchases, .. expenses], sales, unsold, runs, parts, names);
    }
}
