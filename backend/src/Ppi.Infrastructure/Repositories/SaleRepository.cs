using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class SaleRepository(PpiDbContext db) : ISaleRepository
{
    public Task<Sale?> FindAsync(Guid id, CancellationToken ct) =>
        db.Sales.Include(s => s.Boards).FirstOrDefaultAsync(s => s.Id == id, ct);

    public void Add(Sale sale) => db.Sales.Add(sale);

    public void Remove(Sale sale) => db.Sales.Remove(sale);
}
