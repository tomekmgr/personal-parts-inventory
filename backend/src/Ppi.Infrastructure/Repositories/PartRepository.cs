using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class PartRepository(PpiDbContext db) : IPartRepository
{
    public Task<Part?> FindAsync(Guid id, CancellationToken ct) =>
        db
            .Parts.Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public void Add(Part part) => db.Parts.Add(part);

    public void Remove(Part part) => db.Parts.Remove(part);
}
