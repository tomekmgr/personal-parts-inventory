using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

internal static class TmePartExtensions
{
    /// <summary>
    /// Loads the parts that have one of the TME symbols or manufacturer part numbers, oldest first.
    /// </summary>
    public static Task<List<Part>> LoadTmePartsAsync(
        this PpiDbContext db,
        IEnumerable<string> skus,
        IEnumerable<string> numbers,
        CancellationToken ct
    )
    {
        var symbols = skus.Select(s => s.ToUpperInvariant()).Distinct().ToList();
        var normalized = numbers.Select(Part.NormalizeNumber).OfType<string>().Distinct().ToList();
        return db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .Where(p =>
                normalized.Contains(p.ManufacturerPartNumber!.ToUpper())
                || p.Vendors.Any(v =>
                    v.Vendor.NormalizedName == "TME" && symbols.Contains(v.Sku!.ToUpper())
                )
            )
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
    }

    /// <summary>Picks a part by the TME symbol first, because different makers can use the same part number.</summary>
    public static Part? PickTmePart(this IReadOnlyList<Part> parts, string sku, string number) =>
        parts.FirstOrDefault(p =>
            p.Vendors.Any(v =>
                v.Vendor.NormalizedName == "TME"
                && string.Equals(v.Sku, sku, StringComparison.OrdinalIgnoreCase)
            )
        )
        ?? parts.FirstOrDefault(p =>
            Part.NormalizeNumber(p.ManufacturerPartNumber) == Part.NormalizeNumber(number)
        );
}
