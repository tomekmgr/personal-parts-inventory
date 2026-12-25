using System.Globalization;
using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Locations;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListLocationsQueryHandler(PpiDbContext db)
    : IQueryHandler<ListLocationsQuery, List<LocationDto>>
{
    // So that "Drawer 10" comes after "Drawer 9".
    private static readonly StringComparer ByNumber = StringComparer.Create(
        CultureInfo.InvariantCulture,
        CompareOptions.NumericOrdering | CompareOptions.IgnoreCase
    );

    public async Task<ErrorOr<List<LocationDto>>> HandleAsync(
        ListLocationsQuery query,
        CancellationToken ct
    )
    {
        var locations = await db.Parts.ListLocationSpellingsAsync(ct);
        return locations
            .Select(l => new LocationDto(l.First().Spelling, l.Sum(s => s.Parts)))
            .OrderBy(l => l.Name, ByNumber)
            .ToList();
    }
}
