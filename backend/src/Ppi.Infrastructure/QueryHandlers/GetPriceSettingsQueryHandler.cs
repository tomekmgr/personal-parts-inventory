using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Settings;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetPriceSettingsQueryHandler(PpiDbContext db)
    : IQueryHandler<GetPriceSettingsQuery, PriceSettingsDto>
{
    public async Task<ErrorOr<PriceSettingsDto>> HandleAsync(
        GetPriceSettingsQuery query,
        CancellationToken ct
    ) =>
        PriceSettingsDto.From(
            await db.PriceSettings.AsNoTracking().FirstOrDefaultAsync(ct)
                ?? PriceSettings.CreateDefault()
        );
}
