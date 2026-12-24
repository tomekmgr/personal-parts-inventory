using Ppi.Domain;

namespace Ppi.Application.Parts;

/// <summary>What a user enters to create a part or to replace one.</summary>
public sealed record PartInput
{
    public string? Name { get; init; }
    public string? ManufacturerPartNumber { get; init; }
    public string? Manufacturer { get; init; }
    public string? Category { get; init; }
    public string? Package { get; init; }
    public string? Location { get; init; }
    public string? Notes { get; init; }
    public int? QuantityInStock { get; init; }
    public IReadOnlyList<PartVendorInput?>? Vendors { get; init; }

    internal PartDetails ToDetails() =>
        new(
            Name,
            QuantityInStock,
            ManufacturerPartNumber,
            Manufacturer,
            Category,
            Package,
            Location,
            Notes
        );
}

public sealed record PartVendorInput
{
    public string? VendorName { get; init; }
    public string? Sku { get; init; }
    public string? Url { get; init; }
    public decimal? UnitPrice { get; init; }
    public string? Currency { get; init; }
}
