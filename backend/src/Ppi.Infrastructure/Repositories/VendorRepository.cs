using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class VendorRepository(PpiDbContext db) : IVendorRepository
{
    public async Task<List<Vendor>> FindOrAddAsync(
        IReadOnlyCollection<Vendor> vendors,
        CancellationToken ct
    )
    {
        var names = vendors.Select(v => v.NormalizedName).ToList();
        var found = await FindAsync(names, ct);
        var missing = vendors
            .ExceptBy(found.Select(v => v.NormalizedName), v => v.NormalizedName)
            .ToList();
        foreach (var vendor in missing)
        {
            // The database checks and adds in one step, so two requests can't both add the same vendor.
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "Vendors" ("Id", "Name", "NormalizedName")
                VALUES ({vendor.Id}, {vendor.Name}, {vendor.NormalizedName})
                ON CONFLICT ("NormalizedName") DO NOTHING
                """,
                ct
            );
        }

        return missing.Count == 0 ? found : await FindAsync(names, ct);
    }

    // Tracked, so that a part linked to one of these doesn't insert it again.
    private Task<List<Vendor>> FindAsync(List<string> names, CancellationToken ct) =>
        db.Vendors.Where(v => names.Contains(v.NormalizedName)).ToListAsync(ct);
}
