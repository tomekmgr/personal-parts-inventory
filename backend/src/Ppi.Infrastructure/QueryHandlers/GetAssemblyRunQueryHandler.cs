using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetAssemblyRunQueryHandler(PpiDbContext db)
    : IQueryHandler<GetAssemblyRunQuery, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        GetAssemblyRunQuery query,
        CancellationToken ct
    )
    {
        var run = await db
            .AssemblyRuns.AsNoTrackingWithIdentityResolution()
            .IncludeAll()
            .FirstOrDefaultAsync(r => r.Id == query.Id, ct);
        return run is null ? AssemblyErrors.RunNotFound : AssemblyRunDto.From(run);
    }
}
