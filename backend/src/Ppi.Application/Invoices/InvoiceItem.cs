using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Invoices;

/// <summary>One item of a TME invoice, as TME's CSV file describes it.</summary>
/// <param name="ItemNumber">Where the item is on the invoice, such as "3".</param>
/// <param name="OrderNumber">The order without its line, such as "12345678".</param>
/// <param name="Sku">TME's own symbol for the part.</param>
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

    /// <summary>The manufacturer's part number, or TME's symbol if the file has none.</summary>
    public string? Number => Clean(ManufacturerPartNumber) ?? CleanSku;

    /// <summary>The part as far as the file describes it, for when TME can't be asked.</summary>
    public PartInput ToPart() =>
        new()
        {
            Name = Clean(Description) is { } name
                ? name[..Math.Min(name.Length, PartLimits.Name)]
                : Number,
            ManufacturerPartNumber = Number,
            Manufacturer = Clean(Manufacturer),
            Vendors = [new PartVendorInput { VendorName = "TME", Sku = CleanSku }],
        };

    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
