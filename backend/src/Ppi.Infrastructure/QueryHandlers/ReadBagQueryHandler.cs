using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Parts;
using Ppi.Application.Scan;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ReadBagQueryHandler(PpiDbContext db, IPartSource source)
    : IQueryHandler<ReadBagQuery, ScannedBagDto>
{
    public async Task<ErrorOr<ScannedBagDto>> HandleAsync(ReadBagQuery query, CancellationToken ct)
    {
        var read = BagLabel.Read(query.Text);
        if (read.IsError)
        {
            return read.Errors;
        }

        var label = read.Value;
        var receivedBefore = label.OrderNumber is null
            ? []
            : await db
                .ReceivedBags.Where(b => b.OrderNumber == label.OrderNumber && b.Sku == label.Sku)
                .OrderByDescending(b => b.ReceivedAt)
                .Select(b => new ReceivedBagDto(b.Quantity, b.ReceivedAt))
                .ToListAsync(ct);

        if (await FindPartAsync(label.Sku, label.ManufacturerPartNumber, ct) is { } existing)
        {
            return new ScannedBagDto(label, existing, null, receivedBefore, null);
        }

        // The label can write a number differently from TME's catalog, so look for what TME calls it too.
        var (newPart, problem) = await AskTmeAsync(label, ct);
        existing = await FindPartAsync(label.Sku, newPart.ManufacturerPartNumber!, ct);
        return new ScannedBagDto(
            label,
            existing,
            existing is null ? newPart : null,
            receivedBefore,
            existing is null ? problem : null
        );
    }

    /// <summary>Finds a part by the TME symbol first, because different makers can use the same part number.</summary>
    private async Task<PartDto?> FindPartAsync(string sku, string number, CancellationToken ct)
    {
        var symbol = sku.ToUpperInvariant();
        var normalized = Part.NormalizeNumber(number);
        var found = await db
            .Parts.AsNoTrackingWithIdentityResolution()
            .IncludeSubstitutes()
            .Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .Where(p =>
                p.ManufacturerPartNumber!.ToUpper() == normalized
                || p.Vendors.Any(v =>
                    v.Vendor.NormalizedName == "TME" && v.Sku!.ToUpper() == symbol
                )
            )
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
        var part =
            found.Find(p =>
                p.Vendors.Any(v =>
                    v.Vendor.NormalizedName == "TME"
                    && string.Equals(v.Sku, symbol, StringComparison.OrdinalIgnoreCase)
                )
            ) ?? found.FirstOrDefault();
        return part is null ? null : PartDto.From(part);
    }

    private async Task<(PartInput Part, string? Problem)> AskTmeAsync(
        BagLabel label,
        CancellationToken ct
    )
    {
        List<string> numbers =
        [
            .. new[] { label.Sku, label.ManufacturerPartNumber }.Distinct(
                StringComparer.OrdinalIgnoreCase
            ),
        ];
        var found = await source.FindAsync(numbers, ct);
        if (found.IsError)
        {
            return (label.ToPart(), found.FirstError.Description);
        }

        // Several products can have the same part number, such as cut tape and a full reel.
        var part = found
            .Value.Select(f => f.Part)
            .FirstOrDefault(p =>
                string.Equals(p.Vendors?[0]?.Sku, label.Sku, StringComparison.OrdinalIgnoreCase)
            );
        return part is null
            ? (label.ToPart(), $"TME's catalog doesn't have {label.Sku}.")
            : (part, null);
    }
}
