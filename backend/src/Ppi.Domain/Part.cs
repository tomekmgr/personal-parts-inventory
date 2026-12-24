using ErrorOr;

namespace Ppi.Domain;

/// <summary>An electronic component kept in the inventory.</summary>
public sealed class Part
{
    private readonly List<PartVendor> _vendors = [];

    // For EF Core.
    private Part() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? ManufacturerPartNumber { get; private set; }
    public string? Manufacturer { get; private set; }
    public string? Category { get; private set; }
    public string? Package { get; private set; }
    public string? Location { get; private set; }
    public string? Notes { get; private set; }
    public int QuantityInStock { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<PartVendor> Vendors => _vendors.AsReadOnly();

    /// <summary>Creates a part, or returns every rule that the values break.</summary>
    public static ErrorOr<Part> Create(
        string? name,
        int quantityInStock,
        DateTimeOffset now,
        string? manufacturerPartNumber = null,
        string? manufacturer = null,
        string? category = null,
        string? package = null,
        string? location = null,
        string? notes = null
    )
    {
        var part = new Part
        {
            Id = Guid.CreateVersion7(),
            Name = Text.Clean(name) ?? "",
            ManufacturerPartNumber = Text.Clean(manufacturerPartNumber),
            Manufacturer = Text.Clean(manufacturer),
            Category = Text.Clean(category),
            Package = Text.Clean(package),
            Location = Text.Clean(location),
            Notes = Text.Clean(notes),
            QuantityInStock = quantityInStock,
            CreatedAt = now,
            UpdatedAt = now,
        };

        List<Error> errors = [];
        if (part.Name.Length == 0)
        {
            errors.Add(PartErrors.NameRequired);
        }

        if (quantityInStock < 0)
        {
            errors.Add(PartErrors.QuantityNegative);
        }

        Text.CheckLength(errors, part.Name, PartLimits.Name, "Part.Name", "name");
        Text.CheckLength(
            errors,
            part.ManufacturerPartNumber,
            PartLimits.ShortText,
            "Part.ManufacturerPartNumber",
            "manufacturer part number"
        );
        Text.CheckLength(
            errors,
            part.Manufacturer,
            PartLimits.ShortText,
            "Part.Manufacturer",
            "manufacturer"
        );
        Text.CheckLength(errors, part.Category, PartLimits.ShortText, "Part.Category", "category");
        Text.CheckLength(errors, part.Package, PartLimits.ShortText, "Part.Package", "package");
        Text.CheckLength(errors, part.Location, PartLimits.ShortText, "Part.Location", "location");
        Text.CheckLength(errors, part.Notes, PartLimits.Notes, "Part.Notes", "notes");

        return errors.Count > 0 ? errors : part;
    }

    /// <summary>
    /// Records that a vendor sells this part. The same vendor can be added again with a different SKU,
    /// such as cut tape and full reel.
    /// </summary>
    public ErrorOr<PartVendor> AddVendor(
        Vendor vendor,
        string? sku = null,
        string? url = null,
        decimal? unitPrice = null,
        string? currency = null
    )
    {
        var position = _vendors.Count == 0 ? 0 : _vendors.Max(v => v.Position) + 1;
        var created = PartVendor.Create(Id, vendor, sku, url, unitPrice, currency, position);
        if (created.IsError)
        {
            return created;
        }

        if (_vendors.Any(v => v.VendorId == vendor.Id && v.Sku == created.Value.Sku))
        {
            return PartErrors.VendorRepeated(vendor.Name);
        }

        _vendors.Add(created.Value);
        return created;
    }
}
