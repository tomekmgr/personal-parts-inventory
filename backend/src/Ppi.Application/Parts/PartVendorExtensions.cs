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
        var names = entries.Select(e => Vendor.Normalize(e?.VendorName ?? "")).Distinct().ToList();
        var known = (await vendors.FindByNormalizedNamesAsync(names, ct)).ToDictionary(v =>
            v.NormalizedName
        );

        List<Error> errors = [];
        part.ClearVendors();
        foreach (var entry in entries)
        {
            if (!known.TryGetValue(Vendor.Normalize(entry?.VendorName ?? ""), out var vendor))
            {
                var created = Vendor.Create(entry?.VendorName);
                if (created.IsError)
                {
                    errors.AddRange(created.Errors);
                    continue;
                }

                vendor = created.Value;
                known.Add(vendor.NormalizedName, vendor);
            }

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
