using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal class VendorRepository(PpiDbContext db) : IVendorRepository
{
    public async Task<IReadOnlyList<Vendor>> ListAsync(CancellationToken cancellationToken) =>
        await db.Vendors.AsNoTracking().OrderBy(v => v.NormalizedName).ToListAsync(cancellationToken);

    // Tracked, so that a part linked to one of these doesn't insert it again.
    public async Task<IReadOnlyList<Vendor>> FindByNormalizedNamesAsync(
        IReadOnlyCollection<string> normalizedNames, CancellationToken cancellationToken) =>
        await db.Vendors.Where(v => normalizedNames.Contains(v.NormalizedName)).ToListAsync(cancellationToken);
}
