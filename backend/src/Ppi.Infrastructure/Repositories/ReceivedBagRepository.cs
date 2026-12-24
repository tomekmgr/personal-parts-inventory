using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class ReceivedBagRepository(PpiDbContext db) : IReceivedBagRepository
{
    public Task<bool> ExistsAsync(string orderNumber, string sku, CancellationToken ct) =>
        db.ReceivedBags.AnyAsync(b => b.OrderNumber == orderNumber && b.Sku == sku, ct);

    public void Add(ReceivedBag bag) => db.ReceivedBags.Add(bag);
}
