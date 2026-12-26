using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Invoices;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ReadInvoicesQueryHandler(PpiDbContext db, PartSources sources)
    : IQueryHandler<ReadInvoicesQuery, ReadInvoicesDto>
{
    public async Task<ErrorOr<ReadInvoicesDto>> HandleAsync(
        ReadInvoicesQuery query,
        CancellationToken ct
    )
    {
        var items = (query.Items ?? []).OfType<InvoiceItem>().ToList();
        var costs = (query.Costs ?? []).OfType<InvoiceCost>().ToList();
        if (items.Count + costs.Count == 0)
        {
            return InvoiceErrors.NothingToImport;
        }

        if (items.Count + costs.Count > InvoiceErrors.MaxItems)
        {
            return InvoiceErrors.TooMany;
        }

        if (items.Exists(i => i.CleanSku is null))
        {
            return InvoiceErrors.SkuRequired;
        }

        var added = await FindAddedAsync(items, ct);
        var dates = await FindDatesAsync(added, ct);
        var costsAdded = await FindAddedCostsAsync(costs, ct);
        var scanned = await CountScannedAsync(items, ct);

        var vendor = Vendor.Normalize(query.Vendor ?? "");
        var known = await db.LoadVendorPartsAsync(
            vendor,
            items.Select(i => i.CleanSku!),
            items.Select(i => i.Number!),
            ct
        );
        var missing = items
            .Where(i => known.PickVendorPart(vendor, i.CleanSku!, i.Number!) is null)
            .ToList();
        var (catalog, problem) = await AskVendorAsync(vendor, missing, ct);
        // The file can write a number differently from the vendor's catalog, so look for that number too.
        if (catalog.Count > 0)
        {
            known.AddRange(
                await db.LoadVendorPartsAsync(
                    vendor,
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
                var newPart = catalog.GetValueOrDefault(sku) ?? item.ToPart(query.Vendor);
                var existing =
                    known.PickVendorPart(vendor, sku, item.Number!)
                    ?? known.PickVendorPart(vendor, sku, newPart.ManufacturerPartNumber!);
                var line = ReceivedBag.InvoiceLineOf(item.InvoiceNumber, item.ItemNumber) ?? "";
                return new ReadInvoiceItemDto(
                    existing is null ? null : PartDto.From(existing),
                    existing is null ? newPart : null,
                    added.Contains(line),
                    dates.TryGetValue(line, out var date) ? date : null,
                    scanned.GetValueOrDefault((item.OrderNumber?.Trim() ?? "", sku))
                );
            }),
            costs.ConvertAll(c =>
                ReceivedBag.InvoiceLineOf(c.InvoiceNumber, c.ItemNumber) is { } line
                && costsAdded.Contains(line)
            ),
            problem
        );
    }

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

    /// <summary>Returns when the money for items that were imported before was spent.</summary>
    private async Task<Dictionary<string, DateOnly>> FindDatesAsync(
        HashSet<string> lines,
        CancellationToken ct
    ) =>
        (
            await db
                .Purchases.Where(p => p.PartId != null && lines.Contains(p.InvoiceLine!))
                .Select(p => new { p.InvoiceLine, p.BoughtOn })
                .ToListAsync(ct)
        )
            .GroupBy(p => p.InvoiceLine!)
            .ToDictionary(g => g.Key, g => g.First().BoughtOn);

    private async Task<HashSet<string>> FindAddedCostsAsync(
        List<InvoiceCost> costs,
        CancellationToken ct
    )
    {
        var lines = costs
            .Select(c => ReceivedBag.InvoiceLineOf(c.InvoiceNumber, c.ItemNumber))
            .OfType<string>()
            .ToList();
        return
        [
            .. await db
                .Expenses.Where(e => lines.Contains(e.InvoiceLine!))
                .Select(e => e.InvoiceLine!)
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

    /// <summary>Fetches the parts that aren't in the inventory yet, by the vendor's SKU.</summary>
    private async Task<(Dictionary<string, PartInput> Parts, string? Problem)> AskVendorAsync(
        string vendor,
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
        var found = await sources.Find(vendor).ThenAsync(source => source.FindAsync(numbers, ct));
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
