using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class PhaseSettingsRepository(PpiDbContext db) : IPhaseSettingsRepository
{
    public Task<PhaseSettings?> FindAsync(CancellationToken ct) =>
        db.PhaseSettings.FirstOrDefaultAsync(ct);

    public void Add(PhaseSettings settings) => db.PhaseSettings.Add(settings);
}
