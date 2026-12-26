using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ErrorOr;
using Ppi.Application.Parts;

namespace Ppi.Application.Scan;

/// <summary>
/// What the QR code on a TME bag says, such as "QTY:100 PN:0603B104K101CT PO:12345678/3 MFR:WALSIN
/// MPN:0603B104K101CT CoO:CN RoHS https://www.tme.eu/details/0603B104K101CT".
/// </summary>
public sealed partial record BagLabel(
    string Vendor,
    string Sku,
    string ManufacturerPartNumber,
    string? Manufacturer,
    string? OrderNumber,
    int? Quantity,
    string? Url
)
{
    /// <summary>The order without its line, such as "12345678". Null if the label doesn't say.</summary>
    [JsonIgnore]
    public string? Order => OrderNumber?.Split('/')[0];

    public static ErrorOr<BagLabel> Read(string? text)
    {
        var fields = Field()
            .Matches(text ?? "")
            .GroupBy(m => m.Groups["key"].Value.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First().Groups["value"].Value.Trim());
        string? Get(string key) =>
            fields.GetValueOrDefault(key) is { Length: > 0 } value ? value : null;

        var sku = Get("PN");
        var number = Get("MPN");
        if ((sku ?? number) is not { } known)
        {
            return ScanErrors.NotABagLabel;
        }

        var link = Link().Match(text!);
        return new BagLabel(
            // Only TME's labels look like this. Labels of other vendors need their own reader.
            "TME",
            sku ?? known,
            number ?? known,
            Get("MFR"),
            Get("PO"),
            int.TryParse(
                Get("QTY"),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var quantity
            )
                ? quantity
                : null,
            link.Success ? link.Value : null
        );
    }

    /// <summary>The part as far as the label describes it, for when the vendor can't be asked.</summary>
    public PartInput ToPart() =>
        new()
        {
            Name = ManufacturerPartNumber,
            ManufacturerPartNumber = ManufacturerPartNumber,
            Manufacturer = Manufacturer,
            Vendors =
            [
                new PartVendorInput
                {
                    VendorName = Vendor,
                    Sku = Sku,
                    Url = Url,
                },
            ],
        };

    // A value can contain spaces, such as "MFR:TEXAS INSTRUMENTS". It ends at the next field, "RoHS" or the link.
    [GeneratedRegex(
        @"(?<!\S)(?<key>[A-Za-z]+):(?!//)(?<value>.*?)(?=\s+(?:[A-Za-z]+:|RoHS\b)|\s*$)",
        RegexOptions.Singleline
    )]
    private static partial Regex Field();

    [GeneratedRegex(@"(?<!\S)https?://\S+")]
    private static partial Regex Link();
}
