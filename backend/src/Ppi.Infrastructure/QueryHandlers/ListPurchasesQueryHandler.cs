using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListPurchasesQueryHandler(PpiDbContext db)
    : IQueryHandler<ListPurchasesQuery, List<PurchaseDto>>
{
    public async Task<ErrorOr<List<PurchaseDto>>> HandleAsync(
        ListPurchasesQuery query,
        CancellationToken ct
    ) =>
        await db
            .Purchases.Where(p => p.PartId == query.PartId)
            .OrderByDescending(p => p.BoughtOn)
            .ThenByDescending(p => p.AddedAt)
            .ThenByDescending(p => p.Id)
            .Select(p => new PurchaseDto(p.Id, p.Quantity, p.UnitPrice, p.Currency, p.BoughtOn))
            .ToListAsync(ct);
}
