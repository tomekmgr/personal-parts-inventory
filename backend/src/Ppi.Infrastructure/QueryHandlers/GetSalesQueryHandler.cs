using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Sales;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetSalesQueryHandler(PpiDbContext db, TimeProvider clock)
    : IQueryHandler<GetSalesQuery, SalesDto>
{
    public async Task<ErrorOr<SalesDto>> HandleAsync(GetSalesQuery query, CancellationToken ct)
    {
        var years = await db
            .Sales.Select(s => s.SoldOn.Year)
            .Distinct()
            .OrderByDescending(year => year)
            .ToListAsync(ct);
        var year = query.Year ?? (years.Count > 0 ? years[0] : clock.GetUtcNow().Year);

        var sales = await db
            .Sales.AsNoTracking()
            .IncludeBoards()
            .Where(s => s.SoldOn.Year == year)
            .ToListAsync(ct);
        var names = await db.Projects.ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        return SalesDto.From(years, year, sales, names);
    }
}
