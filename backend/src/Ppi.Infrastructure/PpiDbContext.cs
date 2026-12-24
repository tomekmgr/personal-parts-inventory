using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ppi.Application;
using Ppi.Application.Abstractions;
using Ppi.Domain;

namespace Ppi.Infrastructure;

public class PpiDbContext(DbContextOptions<PpiDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<PartVendor> PartVendors => Set<PartVendor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PpiDbContext).Assembly);

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException e)
        {
            throw new ConflictException("This part was just changed or removed. Reload it and try again.", e);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Vendor names are the only unique values.
            throw new ConflictException("A vendor with this name was just added. Save again.", e);
        }
    }
}
