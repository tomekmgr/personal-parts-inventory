using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

public sealed class UnitOfWork(PpiDbContext dbContext) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        while (true)
        {
            try
            {
                await dbContext.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException e)
                when (e.InnerException
                        is PostgresException
                        {
                            SqlState: PostgresErrorCodes.UniqueViolation,
                            TableName: "Vendors",
                        }
                )
            {
                // Nothing was saved. Every round replaces at least one new vendor, so this ends.
                if (!await UseExistingVendorsAsync(ct))
                {
                    throw;
                }
            }
        }
    }

    /// <summary>
    /// Another request can add a vendor after this one looked for it. Uses that vendor instead of adding
    /// it twice. Returns whether there was one.
    /// </summary>
    private async Task<bool> UseExistingVendorsAsync(CancellationToken ct)
    {
        var added = dbContext
            .ChangeTracker.Entries<Vendor>()
            .Where(e => e.State == EntityState.Added)
            .ToDictionary(e => e.Entity.NormalizedName);
        var existing = await dbContext
            .Vendors.Where(v => added.Keys.Contains(v.NormalizedName))
            .ToListAsync(ct);
        foreach (var vendor in existing)
        {
            var duplicate = added[vendor.NormalizedName];
            foreach (
                var link in dbContext
                    .ChangeTracker.Entries<PartVendor>()
                    .Where(e => e.Entity.VendorId == duplicate.Entity.Id)
                    .ToList()
            )
            {
                link.Reference(l => l.Vendor).CurrentValue = vendor;
            }

            duplicate.State = EntityState.Detached;
        }

        return existing.Count > 0;
    }
}
