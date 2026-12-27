using Ppi.Domain;

namespace Ppi.Application.Parts;

/// <param name="QuantityInStock">In pieces, or in units if the part is itemized.</param>
/// <param name="PackSize">How many units one bought piece gives. 1 if the part isn't itemized.</param>
/// <param name="Unit">What the units are called, such as "pins". Null if the part isn't itemized.</param>
/// <param name="AverageCost">What one piece or unit in stock cost. Null if the user never entered a price.</param>
/// <param name="CostIsEstimated">Whether the average also counts pieces whose price the user didn't enter.</param>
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
    int PackSize,
    string? Unit,
    bool NeedsCount,
    decimal? AverageCost,
    string? CostCurrency,
    bool CostIsEstimated,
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
            part.PackSize,
            part.Unit,
            part.NeedsCount,
            part.AverageCost,
            part.CostCurrency,
            part.CostIsEstimated,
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
