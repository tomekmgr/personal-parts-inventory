using ErrorOr;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

internal static class PartVendorExtensions
{
    /// <summary>
    /// Replaces the part's vendors, creating vendors that don't exist yet.
    /// Returns every rule that the entries break. If there are any, don't save the part.
    /// </summary>
    public static async Task<List<Error>> ReplaceVendorsAsync(
        this Part part,
        IReadOnlyList<PartVendorInput?>? entries,
        IVendorRepository vendors,
        CancellationToken ct
    )
    {
        entries ??= [];
        var named = entries.Select(e => (Entry: e, Vendor: Vendor.Create(e?.VendorName))).ToList();
        var errors = named.SelectMany(n => n.Vendor.ErrorsOrEmptyList).ToList();
        var wanted = named
            .Where(n => !n.Vendor.IsError)
            .Select(n => n.Vendor.Value)
            .DistinctBy(v => v.NormalizedName)
            .ToList();
        var known = (await vendors.FindOrAddAsync(wanted, ct)).ToDictionary(v => v.NormalizedName);

        part.ClearVendors();
        foreach (var (entry, wantedVendor) in named.Where(n => !n.Vendor.IsError))
        {
            var vendor = known[wantedVendor.Value.NormalizedName];
            var added = part.AddVendor(
                vendor,
                entry?.Sku,
                entry?.Url,
                entry?.UnitPrice,
                entry?.Currency
            );
            if (added.IsError)
            {
                errors.AddRange(added.Errors);
            }
        }

        return errors;
    }
}
