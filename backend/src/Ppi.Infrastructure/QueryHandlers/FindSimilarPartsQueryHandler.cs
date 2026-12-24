using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class FindSimilarPartsQueryHandler(PpiDbContext db)
    : IQueryHandler<FindSimilarPartsQuery, List<PartDto>>
{
    public async Task<ErrorOr<List<PartDto>>> HandleAsync(
        FindSimilarPartsQuery query,
        CancellationToken ct
    )
    {
        var parts = await db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .ToListAsync(ct);
        return parts
            .Where(p => PartSimilarity.AreAlike(query.Name ?? "", query.Package, p.Name, p.Package))
            .OrderByDescending(p => p.QuantityInStock)
            .ThenBy(p => p.Id)
            .Select(PartDto.From)
            .ToList();
    }
}
