using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Invoices;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ReadInvoicesQueryHandler(PpiDbContext db, IPartSource source)
    : IQueryHandler<ReadInvoicesQuery, ReadInvoicesDto>
{
    public async Task<ErrorOr<ReadInvoicesDto>> HandleAsync(
        ReadInvoicesQuery query,
        CancellationToken ct
    )
    {
        var items = (query.Items ?? []).OfType<InvoiceItem>().ToList();
        if (items.Count == 0)
        {
            return InvoiceErrors.NothingToImport;
        }

        if (items.Count > InvoiceErrors.MaxItems)
        {
            return InvoiceErrors.TooMany;
        }

        if (items.Exists(i => i.CleanSku is null))
        {
            return InvoiceErrors.SkuRequired;
        }

        var added = await FindAddedAsync(items, ct);
        var scanned = await CountScannedAsync(items, ct);

        var known = await LoadPartsAsync(items, ct);
        var missing = items.Where(i => known.PickTmePart(i.CleanSku!, i.Number!) is null).ToList();
        var (catalog, problem) = await AskTmeAsync(missing, ct);
        // The file can write a number differently from TME's catalog, so look for what TME calls it too.
        if (catalog.Count > 0)
        {
            known.AddRange(
                await db.LoadTmePartsAsync(
                    [],
                    catalog.Values.Select(p => p.ManufacturerPartNumber!),
                    ct
                )
            );
        }

        return new ReadInvoicesDto(
            items.ConvertAll(item =>
            {
                var sku = item.CleanSku!;
                var newPart = catalog.GetValueOrDefault(sku) ?? item.ToPart();
                var existing =
                    known.PickTmePart(sku, item.Number!)
                    ?? known.PickTmePart(sku, newPart.ManufacturerPartNumber!);
                return new ReadInvoiceItemDto(
                    existing is null ? null : PartDto.From(existing),
                    existing is null ? newPart : null,
                    ReceivedBag.InvoiceLineOf(item.InvoiceNumber, item.ItemNumber) is { } line
                        && added.Contains(line),
                    scanned.GetValueOrDefault((item.OrderNumber?.Trim() ?? "", sku))
                );
            }),
            problem
        );
    }

    private Task<List<Part>> LoadPartsAsync(List<InvoiceItem> items, CancellationToken ct) =>
        db.LoadTmePartsAsync(items.Select(i => i.CleanSku!), items.Select(i => i.Number!), ct);

    private async Task<HashSet<string>> FindAddedAsync(
        List<InvoiceItem> items,
        CancellationToken ct
    )
    {
        var lines = items
            .Select(i => ReceivedBag.InvoiceLineOf(i.InvoiceNumber, i.ItemNumber))
            .OfType<string>()
            .ToList();
        return
        [
            .. await db
                .ReceivedBags.Where(b => lines.Contains(b.InvoiceLine!))
                .Select(b => b.InvoiceLine!)
                .ToListAsync(ct),
        ];
    }

    /// <summary>Counts the pieces from scanned bags, by order and symbol.</summary>
    private async Task<Dictionary<(string Order, string Sku), int>> CountScannedAsync(
        List<InvoiceItem> items,
        CancellationToken ct
    )
    {
        var skus = items.Select(i => i.CleanSku!).Distinct().ToList();
        var bags = await db
            .ReceivedBags.Where(b =>
                b.InvoiceLine == null && b.OrderNumber != null && skus.Contains(b.Sku)
            )
            .Select(b => new
            {
                b.OrderNumber,
                b.Sku,
                b.Quantity,
            })
            .ToListAsync(ct);
        return bags.GroupBy(b => (b.OrderNumber!.Split('/')[0], b.Sku))
            .ToDictionary(
                g => g.Key,
                g => (int)Math.Min(g.Sum(b => (long)b.Quantity), int.MaxValue)
            );
    }

    /// <summary>Fetches the parts that aren't in the inventory yet, by TME symbol.</summary>
    private async Task<(Dictionary<string, PartInput> Parts, string? Problem)> AskTmeAsync(
        List<InvoiceItem> items,
        CancellationToken ct
    )
    {
        Dictionary<string, PartInput> parts = new(StringComparer.OrdinalIgnoreCase);
        if (items.Count == 0)
        {
            return (parts, null);
        }

        List<string> numbers =
        [
            .. items
                .SelectMany(i => new[] { i.CleanSku!, i.Number! })
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        var found = await source.FindAsync(numbers, ct);
        if (found.IsError)
        {
            return (parts, found.FirstError.Description);
        }

        foreach (var part in found.Value.Select(f => f.Part))
        {
            if (part.Vendors?[0]?.Sku is { } sku)
            {
                parts.TryAdd(sku, part);
            }
        }

        return (parts, null);
    }
}
