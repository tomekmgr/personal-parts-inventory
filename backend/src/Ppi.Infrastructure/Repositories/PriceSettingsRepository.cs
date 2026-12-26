using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class PriceSettingsRepository(PpiDbContext db) : IPriceSettingsRepository
{
    public Task<PriceSettings?> FindAsync(CancellationToken ct) =>
        db.PriceSettings.FirstOrDefaultAsync(ct);

    public void Add(PriceSettings settings) => db.PriceSettings.Add(settings);
}
