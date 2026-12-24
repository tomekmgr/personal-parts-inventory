namespace Ppi.Api.Data;

/// <summary>An electronic component kept in the inventory.</summary>
public class Part
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? ManufacturerPartNumber { get; set; }
    public string? Manufacturer { get; set; }
    public string? Category { get; set; }
    public string? Package { get; set; }
    public string? Location { get; set; }
    public string? Notes { get; set; }
    public int QuantityInStock { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<PartVendor> Vendors { get; set; } = [];
}
