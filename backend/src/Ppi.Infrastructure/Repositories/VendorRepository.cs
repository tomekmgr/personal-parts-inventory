using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class VendorRepository(PpiDbContext db) : IVendorRepository
{
    // Tracked, so that a part linked to one of these doesn't insert it again.
    public Task<List<Vendor>> FindByNormalizedNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken ct
    ) => db.Vendors.Where(v => names.Contains(v.NormalizedName)).ToListAsync(ct);
}
