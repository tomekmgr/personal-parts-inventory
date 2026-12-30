using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

public sealed class UnitOfWork(PpiDbContext dbContext) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        await dbContext.SaveChangesAsync(ct);
    }
}
