using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class SearchPartsQueryHandler(PpiDbContext db)
    : IQueryHandler<SearchPartsQuery, PartsPageDto>
{
    public async Task<ErrorOr<PartsPageDto>> HandleAsync(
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

        // The id keeps parts with the same name in the same order on every page.
        parts = parts.OrderBy(p => p.Name).ThenBy(p => p.Id);
        if (query.PageSize is not { } pageSize)
        {
            var all = await parts.ToListAsync(ct);
            return new PartsPageDto(all.ConvertAll(PartDto.From), 1, all.Count);
        }

        pageSize = Math.Max(pageSize, 1);
        var total = await parts.CountAsync(ct);
        var lastPage = Math.Max((total - 1) / pageSize + 1, 1);
        var page = Math.Clamp(query.Page, 1, lastPage);
        var found = await parts.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PartsPageDto(found.ConvertAll(PartDto.From), page, total);
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
