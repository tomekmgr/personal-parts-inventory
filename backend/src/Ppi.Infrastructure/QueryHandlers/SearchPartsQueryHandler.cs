using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class SearchPartsQueryHandler(PpiDbContext db)
    : IQueryHandler<SearchPartsQuery, List<PartDto>>
{
    public async Task<ErrorOr<List<PartDto>>> HandleAsync(
        SearchPartsQuery query,
        CancellationToken ct
    )
    {
        IQueryable<Part> parts = db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLike(query.Search.Trim())}%";
            parts = parts.Where(p =>
                EF.Functions.ILike(p.Name, pattern, "\\")
                || EF.Functions.ILike(p.ManufacturerPartNumber!, pattern, "\\")
                || EF.Functions.ILike(p.Manufacturer!, pattern, "\\")
                || EF.Functions.ILike(p.Category!, pattern, "\\")
                || EF.Functions.ILike(p.Package!, pattern, "\\")
                || EF.Functions.ILike(p.Location!, pattern, "\\")
                || p.Vendors.Any(v =>
                    EF.Functions.ILike(v.Vendor.Name, pattern, "\\")
                    || EF.Functions.ILike(v.Sku!, pattern, "\\")
                )
            );
        }

        var found = await parts.OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        return found.ConvertAll(PartDto.From);
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
