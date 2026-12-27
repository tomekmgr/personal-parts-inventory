using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListVendorPricesQueryHandler(PpiDbContext db, PartSources sources)
    : IQueryHandler<ListVendorPricesQuery, List<PartPriceDto>>
{
    public async Task<ErrorOr<List<PartPriceDto>>> HandleAsync(
        ListVendorPricesQuery query,
        CancellationToken ct
    )
    {
        var found = sources.Find(query.Vendor);
        if (found.IsError)
        {
            return found.Errors;
        }

        var source = found.Value;
        var parts = await db
            .Parts.Select(p => new
            {
                p.Id,
                p.QuantityInStock,
                p.PackSize,
                Symbol = p
                    .Vendors.Where(v => v.Vendor.NormalizedName == source.Vendor && v.Sku != null)
                    .OrderBy(v => v.Position)
                    .Select(v => v.Sku!.ToUpper())
                    .FirstOrDefault(),
            })
            .Where(p => p.Symbol != null)
            .ToListAsync(ct);

        var offers = await source.FindPricesAsync([.. parts.Select(p => p.Symbol!).Distinct()], ct);
        if (offers.IsError)
        {
            return offers.Errors;
        }

        List<PartPriceDto> prices = [];
        foreach (var part in parts)
        {
            if (
                offers.Value.TryGetValue(part.Symbol!, out var offer)
                && offer.For((part.QuantityInStock + part.PackSize - 1) / part.PackSize)
                    is { } amount
            )
            {
                prices.Add(
                    new(part.Id, Math.Round(amount / part.PackSize, Price.Decimals), offer.Currency)
                );
            }
        }

        return prices;
    }
}
