using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetPartQueryHandler(PpiDbContext db) : IQueryHandler<GetPartQuery, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(GetPartQuery query, CancellationToken ct)
    {
        var part = await db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .FirstOrDefaultAsync(p => p.Id == query.Id, ct);
        return part is null ? PartErrors.NotFound : PartDto.From(part);
    }
}
