using Ppi.Application.Status;

namespace Ppi.Infrastructure;

internal sealed class DatabaseProbe(PpiDbContext db) : IDatabaseProbe
{
    public Task<bool> IsReachableAsync(CancellationToken ct) => db.Database.CanConnectAsync(ct);
}
