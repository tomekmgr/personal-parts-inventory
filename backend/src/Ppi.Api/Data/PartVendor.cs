namespace Ppi.Api.Data;

/// <summary>
/// One way to buy a part: a vendor plus that vendor's own order code and price.
/// A vendor can appear twice on a part with different SKUs, such as cut tape and full reel.
/// </summary>
public class PartVendor
{
    public Guid Id { get; set; }
    public Guid PartId { get; set; }
    public Guid VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;
    public string? Sku { get; set; }
    public string? Url { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Currency { get; set; }

    /// <summary>Keeps the vendors in the order the user entered them.</summary>
    public int Position { get; set; }
}
