using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class ReceivedBagRepository(PpiDbContext db) : IReceivedBagRepository
{
    public Task<bool> ExistsAsync(
        string orderLine,
        string order,
        string sku,
        CancellationToken ct
    ) => db.ReceivedBags.OfOrder(orderLine, order, sku).AnyAsync(ct);

    public Task<List<string>> FindInvoiceLinesAsync(
        IReadOnlyCollection<string> lines,
        CancellationToken ct
    ) =>
        db
            .ReceivedBags.Where(b => lines.Contains(b.InvoiceLine!))
            .Select(b => b.InvoiceLine!)
            .ToListAsync(ct);

    public void Add(ReceivedBag bag) => db.ReceivedBags.Add(bag);
}
