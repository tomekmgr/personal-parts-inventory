using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <summary>
/// Replaces a vendor's prices of all parts with today's. What the user paid stays as it is.
/// </summary>
public sealed record UpdateVendorPricesCommand(string Vendor) : ICommand<UpdatedVendorPricesDto>;

/// <param name="Updated">How many prices were fetched and saved.</param>
/// <param name="NotFound">How many stayed as they were, because the vendor has no price for them.</param>
public sealed record UpdatedVendorPricesDto(int Updated, int NotFound);

public sealed class UpdateVendorPricesCommandHandler(
    IPartRepository parts,
    PartSources sources,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<UpdateVendorPricesCommand, UpdatedVendorPricesDto>
{
    public async Task<ErrorOr<UpdatedVendorPricesDto>> HandleAsync(
        UpdateVendorPricesCommand command,
        CancellationToken ct
    )
    {
        var vendorSource = sources.Find(command.Vendor);
        if (vendorSource.IsError)
        {
            return vendorSource.Errors;
        }

        var source = vendorSource.Value;
        var offers = (await parts.FindSoldByAsync(source.Vendor, ct))
            .SelectMany(part =>
                part.Vendors.Where(v =>
                        v.Vendor.NormalizedName == source.Vendor && v.Sku is not null
                    )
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
        return new UpdatedVendorPricesDto(updated, offers.Count - updated);
    }
}
