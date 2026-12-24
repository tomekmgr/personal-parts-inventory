using ErrorOr;
using Ppi.Application.Abstractions;

namespace Ppi.Application.Status;

/// <summary>Asks whether the app can reach its database.</summary>
public sealed record GetStatusQuery : IQuery<StatusDto>;

public sealed record StatusDto(bool DatabaseReachable);

internal sealed class GetStatusQueryHandler(IDatabaseProbe database) : IQueryHandler<GetStatusQuery, StatusDto>
{
    public async Task<ErrorOr<StatusDto>> HandleAsync(GetStatusQuery query, CancellationToken ct) =>
        new StatusDto(await database.IsReachableAsync(ct));
}
