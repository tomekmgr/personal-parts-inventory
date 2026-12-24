using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class ApiKeyRepository(PpiDbContext db) : IApiKeyRepository
{
    public Task<ApiKey?> FindAsync(string service, CancellationToken ct) =>
        db.ApiKeys.FirstOrDefaultAsync(k => k.Service == service, ct);

    public void Add(ApiKey key) => db.ApiKeys.Add(key);

    public void Remove(ApiKey key) => db.ApiKeys.Remove(key);
}
