using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <summary>
/// Replaces the TME prices of all parts with today's. What the user paid stays as it is.
/// </summary>
public sealed record UpdateTmePricesCommand : ICommand<UpdatedTmePricesDto>;

/// <param name="Updated">How many TME prices were fetched and saved.</param>
/// <param name="NotFound">How many stayed as they were, because TME has no price for them.</param>
public sealed record UpdatedTmePricesDto(int Updated, int NotFound);

public sealed class UpdateTmePricesCommandHandler(
    IPartRepository parts,
    IPartSource source,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<UpdateTmePricesCommand, UpdatedTmePricesDto>
{
    private const string Tme = "TME";

    public async Task<ErrorOr<UpdatedTmePricesDto>> HandleAsync(
        UpdateTmePricesCommand command,
        CancellationToken ct
    )
    {
        var offers = (await parts.FindSoldByAsync(Tme, ct))
            .SelectMany(part =>
                part.Vendors.Where(v => v.Vendor.NormalizedName == Tme && v.Sku is not null)
                    .Select(v => (Part: part, Vendor: v, Symbol: v.Sku!.ToUpperInvariant()))
            )
            .ToList();
        var found = await source.FindPricesAsync([.. offers.Select(o => o.Symbol).Distinct()], ct);
        if (found.IsError)
        {
            return found.Errors;
        }

        var updated = 0;
        foreach (var (part, vendor, symbol) in offers)
        {
            // The price for the smallest amount, like when a part is imported.
            if (!found.Value.TryGetValue(symbol, out var prices) || prices.For(1) is not { } amount)
            {
                continue;
            }

            var changed = part.ChangeVendorPrice(
                vendor.Id,
                amount,
                prices.Currency,
                clock.GetUtcNow()
            );
            if (changed.IsError)
            {
                return changed.Errors;
            }

            updated++;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new UpdatedTmePricesDto(updated, offers.Count - updated);
    }
}
