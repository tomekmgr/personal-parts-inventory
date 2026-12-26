using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class PurchaseRepository(PpiDbContext db) : IPurchaseRepository
{
    public Task<Purchase?> FindAsync(Guid id, CancellationToken ct) =>
        db.Purchases.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<Purchase>> FindByInvoiceLinesAsync(
        IReadOnlyCollection<string> lines,
        CancellationToken ct
    ) => db.Purchases.Where(p => lines.Contains(p.InvoiceLine!)).ToListAsync(ct);

    public void Remove(Purchase purchase) => db.Purchases.Remove(purchase);
}
