using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Status;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetStatusQueryHandler(PpiDbContext db)
    : IQueryHandler<GetStatusQuery, StatusDto>
{
    public async Task<ErrorOr<StatusDto>> HandleAsync(GetStatusQuery query, CancellationToken ct) =>
        new StatusDto(await db.Database.CanConnectAsync(ct));
}
