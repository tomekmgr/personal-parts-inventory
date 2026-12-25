using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Locations;
using Ppi.Application.Parts;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetLocationQueryHandler(PpiDbContext db)
    : IQueryHandler<GetLocationQuery, LocationContentsDto>
{
    public async Task<ErrorOr<LocationContentsDto>> HandleAsync(
        GetLocationQuery query,
        CancellationToken ct
    )
    {
        var name = query.Name?.Trim() ?? "";
        var locations = await db.Parts.ListLocationSpellingsAsync(ct);
        List<string> spellings = [.. locations[name].Select(s => s.Spelling)];
        if (spellings.Count == 0)
        {
            return new LocationContentsDto(name, []);
        }

        var parts = await db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .Where(p => spellings.Contains(p.Location!))
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
        return new LocationContentsDto(spellings[0], parts.ConvertAll(PartDto.From));
    }
}
