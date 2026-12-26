using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class LookUpPartsQueryHandler(PpiDbContext db, PartSources sources)
    : IQueryHandler<LookUpPartsQuery, List<PartLookupDto>>
{
    public async Task<ErrorOr<List<PartLookupDto>>> HandleAsync(
        LookUpPartsQuery query,
        CancellationToken ct
    )
    {
        var numbers = (query.Numbers ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (numbers.Count == 0)
        {
            return ImportErrors.NothingToImport;
        }

        if (numbers.Count > ImportErrors.MaxParts)
        {
            return ImportErrors.TooMany;
        }

        var source = sources.Find(query.Vendor);
        if (source.IsError)
        {
            return source.Errors;
        }

        var found = await source.Value.FindAsync(numbers, ct);
        if (found.IsError)
        {
            return found.Errors;
        }

        var foundNumbers = found
            .Value.Select(f => Part.NormalizeNumber(f.Part.ManufacturerPartNumber))
            .OfType<string>()
            .Distinct()
            .ToList();
        var existing = (
            await db
                .Parts.Where(p => foundNumbers.Contains(p.ManufacturerPartNumber!.ToUpper()))
                .Select(p => new { p.Id, Number = p.ManufacturerPartNumber! })
                .ToListAsync(ct)
        ).ToLookup(p => Part.NormalizeNumber(p.Number), p => (Guid?)p.Id);

        var matches = found.Value.ToLookup(
            f => f.Number,
            f => new PartMatchDto(
                f.Part,
                existing[Part.NormalizeNumber(f.Part.ManufacturerPartNumber)].FirstOrDefault()
            )
        );
        return numbers.ConvertAll(n => new PartLookupDto(n, [.. matches[n]]));
    }
}
