using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Invoices;

/// <summary>One item of a vendor's invoice, as the vendor's file describes it.</summary>
/// <param name="ItemNumber">Where the item is on the invoice, such as "3".</param>
/// <param name="OrderNumber">The order without its line, such as "12345678".</param>
/// <param name="Sku">The vendor's own number for the part.</param>
public sealed record InvoiceItem(
    string? InvoiceNumber,
    string? ItemNumber,
    string? OrderNumber,
    string? Sku,
    string? ManufacturerPartNumber,
    string? Manufacturer,
    string? Description
)
{
    public string? CleanSku => Clean(Sku);

    /// <summary>The manufacturer's part number, or the vendor's if the file has none.</summary>
    public string? Number => Clean(ManufacturerPartNumber) ?? CleanSku;

    /// <summary>The part as far as the file describes it, for when the vendor can't be asked.</summary>
    public PartInput ToPart(string? vendor) =>
        new()
        {
            Name = Clean(Description) is { } name
                ? name[..Math.Min(name.Length, PartLimits.Name)]
                : Number,
            ManufacturerPartNumber = Number,
            Manufacturer = Clean(Manufacturer),
            Vendors = [new PartVendorInput { VendorName = vendor, Sku = CleanSku }],
        };

    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
