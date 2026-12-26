using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Projects;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class MatchBomQueryHandler(PpiDbContext db, PartSources sources)
    : IQueryHandler<MatchBomQuery, BomMatchesDto>
{
    // Shorter part numbers say too little to tell that one is the beginning of the other.
    private const int MinComparedLength = 4;

    public async Task<ErrorOr<BomMatchesDto>> HandleAsync(MatchBomQuery query, CancellationToken ct)
    {
        var vendor = sources.Find(query.Vendor);
        if (vendor.IsError)
        {
            return vendor.Errors;
        }

        var source = vendor.Value;
        var lines = (query.Lines ?? []).Select(l => ReadLine(l, source)).ToList();
        if (lines.Count > ProjectLimits.Lines)
        {
            return ProjectErrors.TooManyLines;
        }

        var inventory = await ReadInventoryAsync(ct);
        var unknown = lines
            .SelectMany(l => l.Numbers)
            .Where(n => !inventory.Contains(PartNumbers.Simplify(n)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        ILookup<string, Candidate> catalog = Enumerable.Empty<Candidate>().ToLookup(_ => "");
        List<string> problems = [];
        if (unknown.Count > 0)
        {
            var found = await source.FindAsync(unknown, ct);
            if (found.IsError)
            {
                problems.AddRange(found.Errors.Select(e => e.Description));
            }
            else
            {
                catalog = found
                    .Value.SelectMany(f =>
                        FromCatalog(f, inventory)
                            .Select(c => (Number: PartNumbers.Simplify(f.Number), Candidate: c))
                    )
                    .ToLookup(f => f.Number, f => f.Candidate);
            }
        }

        return new BomMatchesDto(
            [.. lines.Select(l => Match(l, number => Find(number, inventory, catalog)))],
            problems
        );
    }

    private static Line ReadLine(BomLineInput? line, IPartSource source)
    {
        var number = line?.PartNumber?.Trim();
        return new(
            // KiCad writes "~" for an empty field.
            string.IsNullOrEmpty(number)
            || PartNumbers.Simplify(number).Length == 0
                ? null
                : number,
            [.. (line?.Links ?? []).Select(source.ReadLink).Where(numbers => numbers.Count > 0)]
        );
    }

    /// <summary>The parts in the inventory, by manufacturer part number and by SKU.</summary>
    private async Task<ILookup<string, Candidate>> ReadInventoryAsync(CancellationToken ct)
    {
        var parts = await db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
        return parts
            .Select(p => new Candidate(
                p.Id.ToString(),
                [
                    .. p
                        .Vendors.Select(v => v.Sku)
                        .Append(p.ManufacturerPartNumber)
                        .OfType<string>()
                        .Select(PartNumbers.Simplify)
                        .Where(n => n.Length > 0)
                        .Distinct(),
                ],
                new BomCandidateDto(ProjectPartDto.From(p), null)
            ))
            .SelectMany(c => c.Numbers.Select(n => (Number: n, Candidate: c)))
            .ToLookup(c => c.Number, c => c.Candidate);
    }

    /// <summary>A part from the catalog, or the parts in the inventory that it turns out to be.</summary>
    private static IEnumerable<Candidate> FromCatalog(
        SourcePart found,
        ILookup<string, Candidate> inventory
    )
    {
        var number = PartNumbers.Simplify(found.Part.ManufacturerPartNumber ?? "");
        if (inventory.Contains(number))
        {
            return inventory[number];
        }

        var sku = found.Part.Vendors?.FirstOrDefault()?.Sku ?? "";
        return
        [
            new Candidate(
                $"new {sku}",
                [
                    .. new[] { number, PartNumbers.Simplify(sku) }
                        .Where(n => n.Length > 0)
                        .Distinct(),
                ],
                new BomCandidateDto(null, found.Part)
            ),
        ];
    }

    private static List<Candidate> Find(
        string number,
        ILookup<string, Candidate> inventory,
        ILookup<string, Candidate> catalog
    )
    {
        var key = PartNumbers.Simplify(number);
        return [.. inventory.Contains(key) ? inventory[key] : catalog[key]];
    }

    private static BomLineMatchDto Match(Line line, Func<string, List<Candidate>> find)
    {
        // The link comes first, because it names one exact product.
        var linked = line
            .Links.Select(numbers => numbers.SelectMany(find).DistinctBy(c => c.Key).ToList())
            .Where(found => found.Count > 0)
            .ToList();
        var named = line.PartNumber is null ? [] : find(line.PartNumber);
        var fromLinks = linked.SelectMany(found => found).DistinctBy(c => c.Key).ToList();

        var linksDiffer = linked.Any(found => !found.Any(c => linked[0].Any(f => f.Key == c.Key)));
        var numberDiffers =
            line.PartNumber is not null
            && fromLinks.Count > 0
            && !named.Any(n => fromLinks.Any(l => l.Key == n.Key))
            && !fromLinks.SelectMany(c => c.Numbers).Any(n => AreAlike(n, line.PartNumber));

        var linkNumber = line.Links.FirstOrDefault()?[0];
        return new BomLineMatchDto(
            line.PartNumber ?? linkNumber,
            linkNumber,
            [.. fromLinks.Concat(named).DistinctBy(c => c.Key).Select(c => c.Part)],
            linksDiffer || numberDiffers
        );
    }

    /// <summary>
    /// Whether one number continues the other. People often write "LDI8119" for "LDI8119-3.3EN".
    /// </summary>
    private static bool AreAlike(string simplified, string number)
    {
        var other = PartNumbers.Simplify(number);
        return Math.Min(simplified.Length, other.Length) >= MinComparedLength
            && (
                simplified.StartsWith(other, StringComparison.Ordinal)
                || other.StartsWith(simplified, StringComparison.Ordinal)
            );
    }

    /// <param name="Links">For each product link, the numbers that it can mean.</param>
    private sealed record Line(string? PartNumber, IReadOnlyList<IReadOnlyList<string>> Links)
    {
        public IEnumerable<string> Numbers =>
            Links.SelectMany(numbers => numbers).Concat(PartNumber is null ? [] : [PartNumber]);
    }

    /// <param name="Key">The same for two candidates that are the same part.</param>
    /// <param name="Numbers">Every number that the part goes by, simplified.</param>
    private sealed record Candidate(
        string Key,
        IReadOnlyList<string> Numbers,
        BomCandidateDto Part
    );
}
