using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class VendorRepository(PpiDbContext db) : IVendorRepository
{
    // Tracked, so that a part linked to one of these doesn't insert it again.
    // Reading from Local also finds vendors that were added but not saved yet.
    public async Task<List<Vendor>> FindByNormalizedNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken ct
    )
    {
        await db.Vendors.Where(v => names.Contains(v.NormalizedName)).LoadAsync(ct);
        return [.. db.Vendors.Local.Where(v => names.Contains(v.NormalizedName))];
    }
}
