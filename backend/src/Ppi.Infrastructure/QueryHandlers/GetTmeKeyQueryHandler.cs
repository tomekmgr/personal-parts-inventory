using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Settings;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetTmeKeyQueryHandler(PpiDbContext db)
    : IQueryHandler<GetTmeKeyQuery, TmeKeyDto>
{
    public async Task<ErrorOr<TmeKeyDto>> HandleAsync(GetTmeKeyQuery query, CancellationToken ct) =>
        TmeKeyDto.From(
            await db.ApiKeys.AsNoTracking().FirstOrDefaultAsync(k => k.Service == ApiKey.Tme, ct)
        );
}
