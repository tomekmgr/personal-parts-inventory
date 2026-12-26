using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Parts;
using Ppi.Application.Scan;
using Ppi.Domain;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ReadBagQueryHandler(PpiDbContext db, PartSources sources)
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
                .ReceivedBags.OfOrder(label.OrderNumber, label.Order!, label.Sku)
                .OrderByDescending(b => b.ReceivedAt)
                .Select(b => new ReceivedBagDto(b.Quantity, b.ReceivedAt, b.InvoiceLine != null))
                .ToListAsync(ct);

        if (await FindPartAsync(label, label.ManufacturerPartNumber, ct) is { } existing)
        {
            var prices = await sources
                .Find(label.Vendor)
                .ThenAsync(source => source.FindPricesAsync(label.Sku, ct));
            return new ScannedBagDto(
                label,
                existing,
                null,
                receivedBefore,
                // The price is only a suggestion, so the user doesn't need to know why there is none.
                prices.IsError
                    ? null
                    : PriceOf(prices.Value, label),
                null
            );
        }

        // The label can write a number differently from the vendor's catalog, so look for that number too.
        var (newPart, newPrices, problem) = await AskVendorAsync(label, ct);
        existing = await FindPartAsync(label, newPart.ManufacturerPartNumber!, ct);
        return new ScannedBagDto(
            label,
            existing,
            existing is null ? newPart : null,
            receivedBefore,
            PriceOf(newPrices, label),
            existing is null ? problem : null
        );
    }

    private static BagPriceDto? PriceOf(SourcePrices? prices, BagLabel label) =>
        prices?.For(label.Quantity ?? 1) is { } amount ? new(amount, prices.Currency) : null;

    private async Task<PartDto?> FindPartAsync(BagLabel label, string number, CancellationToken ct)
    {
        var vendor = Vendor.Normalize(label.Vendor);
        var parts = await db.LoadVendorPartsAsync(vendor, [label.Sku], [number], ct);
        return parts.PickVendorPart(vendor, label.Sku, number) is { } part
            ? PartDto.From(part)
            : null;
    }

    private async Task<(PartInput Part, SourcePrices? Prices, string? Problem)> AskVendorAsync(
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
        var found = await sources
            .Find(label.Vendor)
            .ThenAsync(source => source.FindAsync(numbers, ct));
        if (found.IsError)
        {
            return (label.ToPart(), null, found.FirstError.Description);
        }

        // Several products can have the same part number, such as cut tape and a full reel.
        var match = found.Value.FirstOrDefault(f =>
            string.Equals(f.Part.Vendors?[0]?.Sku, label.Sku, StringComparison.OrdinalIgnoreCase)
        );
        return match is null
            ? (label.ToPart(), null, $"{label.Vendor}'s catalog doesn't have {label.Sku}.")
            : (match.Part, match.Prices, null);
    }
}
