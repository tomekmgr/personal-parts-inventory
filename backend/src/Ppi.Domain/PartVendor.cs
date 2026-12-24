using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// One way to buy a part: a vendor plus that vendor's own order code and price.
/// Created through <see cref="Part.AddVendor"/>, because it can't exist without its part.
/// </summary>
public sealed class PartVendor
{
    // For EF Core.
    private PartVendor() { }

    public Guid Id { get; private set; }
    public Guid PartId { get; private set; }
    public Guid VendorId { get; private set; }
    public Vendor Vendor { get; private set; } = null!;
    public string? Sku { get; private set; }
    public string? Url { get; private set; }
    public decimal? UnitPrice { get; private set; }
    public string? Currency { get; private set; }

    /// <summary>Keeps the vendors in the order the user entered them.</summary>
    public int Position { get; private set; }

    internal static ErrorOr<PartVendor> Create(
        Guid partId,
        Vendor vendor,
        string? sku,
        string? url,
        decimal? unitPrice,
        string? currency,
        int position
    )
    {
        var partVendor = new PartVendor
        {
            Id = Guid.CreateVersion7(),
            PartId = partId,
            VendorId = vendor.Id,
            Vendor = vendor,
            Sku = Text.Clean(sku),
            Url = Text.Clean(url),
            UnitPrice = unitPrice,
            Currency = Text.Clean(currency)?.ToUpperInvariant(),
            Position = position,
        };

        List<Error> errors = [];
        Text.CheckLength(errors, partVendor.Sku, PartLimits.ShortText, "PartVendor.Sku", "SKU");
        Text.CheckLength(errors, partVendor.Url, PartLimits.Url, "PartVendor.Url", "link");

        // The link is shown as a clickable address, so only web addresses are safe to store.
        if (
            partVendor.Url is { } link
            && !(
                Uri.TryCreate(link, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            )
        )
        {
            errors.Add(PartVendorErrors.UrlNotWeb);
        }

        if (unitPrice is < 0 or > PartLimits.UnitPrice)
        {
            errors.Add(PartVendorErrors.UnitPriceOutOfRange);
        }

        if (partVendor.Currency is null)
        {
            if (unitPrice is not null)
            {
                errors.Add(PartVendorErrors.CurrencyRequired);
            }
        }
        else if (
            partVendor.Currency.Length != 3
            || !partVendor.Currency.All(char.IsAsciiLetterUpper)
        )
        {
            errors.Add(PartVendorErrors.CurrencyInvalid);
        }

        return errors.Count > 0 ? errors : partVendor;
    }
}
