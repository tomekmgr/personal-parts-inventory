namespace Ppi.Domain.Repositories;

public interface IApiKeyRepository
{
    Task<ApiKey?> FindAsync(string service, CancellationToken ct);

    void Add(ApiKey key);

    void Remove(ApiKey key);
}
