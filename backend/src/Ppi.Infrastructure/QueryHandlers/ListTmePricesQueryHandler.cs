using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Application.Parts;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListTmePricesQueryHandler(PpiDbContext db, IPartSource source)
    : IQueryHandler<ListTmePricesQuery, List<PartPriceDto>>
{
    public async Task<ErrorOr<List<PartPriceDto>>> HandleAsync(
        ListTmePricesQuery query,
        CancellationToken ct
    )
    {
        var parts = await db
            .Parts.Select(p => new
            {
                p.Id,
                p.QuantityInStock,
                Symbol = p
                    .Vendors.Where(v => v.Vendor.NormalizedName == "TME" && v.Sku != null)
                    .OrderBy(v => v.Position)
                    .Select(v => v.Sku!.ToUpper())
                    .FirstOrDefault(),
            })
            .Where(p => p.Symbol != null)
            .ToListAsync(ct);

        var found = await source.FindPricesAsync([.. parts.Select(p => p.Symbol!).Distinct()], ct);
        if (found.IsError)
        {
            return found.Errors;
        }

        List<PartPriceDto> prices = [];
        foreach (var part in parts)
        {
            if (
                found.Value.TryGetValue(part.Symbol!, out var offer)
                && offer.For(part.QuantityInStock) is { } amount
            )
            {
                prices.Add(new(part.Id, amount, offer.Currency));
            }
        }

        return prices;
    }
}
