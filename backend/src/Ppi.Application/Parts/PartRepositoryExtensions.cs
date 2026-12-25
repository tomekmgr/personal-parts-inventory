using ErrorOr;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

internal static class PartRepositoryExtensions
{
    /// <summary>
    /// Adds a new part without stock. If the inventory has its part number by now, for example because
    /// it was added on another device, returns that part instead.
    /// </summary>
    public static async Task<ErrorOr<Part>> FindOrAddAsync(
        this IPartRepository parts,
        PartInput input,
        IVendorRepository vendors,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        if (
            Part.NormalizeNumber(input.ManufacturerPartNumber) is { } number
            && (await parts.FindByManufacturerPartNumbersAsync([number], ct)) is [var existing, ..]
        )
        {
            return await parts.FindAsync(existing.Id, ct) is { } found
                ? found
                : PartErrors.NotFound;
        }

        var created = Part.Create((input with { QuantityInStock = 0 }).ToDetails(), now);
        if (created.IsError)
        {
            return created.Errors;
        }

        var part = created.Value;
        var errors = await part.ReplaceVendorsAsync(input.Vendors, vendors, ct);
        if (errors.Count > 0)
        {
            return errors;
        }

        parts.Add(part);
        return part;
    }
}
