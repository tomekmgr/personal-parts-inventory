using Ppi.Domain;

namespace Ppi.Application.Parts;

public sealed record PartDto(
    Guid Id,
    string Name,
    string? ManufacturerPartNumber,
    string? Manufacturer,
    string? Category,
    string? Package,
    string? Location,
    string? Notes,
    int QuantityInStock,
    bool NeedsCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PartVendorDto> Vendors,
    IReadOnlyList<SubstituteDto> Substitutes
)
{
    public static PartDto From(Part part) =>
        new(
            part.Id,
            part.Name,
            part.ManufacturerPartNumber,
            part.Manufacturer,
            part.Category,
            part.Package,
            part.Location,
            part.Notes,
            part.QuantityInStock,
            part.NeedsCount,
            part.CreatedAt,
            part.UpdatedAt,
            [
                .. part
                    .Vendors.OrderBy(v => v.Position)
                    .Select(v => new PartVendorDto(
                        v.VendorId,
                        v.Vendor.Name,
                        v.Sku,
                        v.Url,
                        v.UnitPrice,
                        v.Currency
                    )),
            ],
            SubstituteDto.ListFor(part)
        );
}

public sealed record PartVendorDto(
    Guid VendorId,
    string VendorName,
    string? Sku,
    string? Url,
    decimal? UnitPrice,
    string? Currency
);
