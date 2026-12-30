using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Settings;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetPhaseSettingsQueryHandler(PpiDbContext db)
    : IQueryHandler<GetPhaseSettingsQuery, PhaseSettingsDto>
{
    public async Task<ErrorOr<PhaseSettingsDto>> HandleAsync(
        GetPhaseSettingsQuery query,
        CancellationToken ct
    ) =>
        PhaseSettingsDto.From(
            await db.PhaseSettings.AsNoTracking().FirstOrDefaultAsync(ct)
                ?? PhaseSettings.CreateDefault()
        );
}
