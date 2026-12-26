using ErrorOr;
using Ppi.Application.Parts;

namespace Ppi.Application.Import;

/// <summary>A vendor's catalog that parts can be fetched from.</summary>
public interface IPartSource
{
    /// <summary>The vendor's name, as <see cref="Domain.Vendor.Normalize"/> writes it.</summary>
    string Vendor { get; }

    /// <summary>
    /// Finds parts by manufacturer part number or by the vendor's own symbol.
    /// Numbers that the vendor doesn't know are left out of the result.
    /// </summary>
    Task<ErrorOr<IReadOnlyList<SourcePart>>> FindAsync(
        IReadOnlyList<string> numbers,
        CancellationToken ct
    );

    /// <summary>Gets today's prices of one of the vendor's own symbols. Null if the vendor has none for it.</summary>
    Task<ErrorOr<SourcePrices?>> FindPricesAsync(string symbol, CancellationToken ct);

    /// <summary>
    /// Gets today's prices of many of the vendor's own symbols, by upper-case symbol.
    /// Symbols without a price are left out.
    /// </summary>
    Task<ErrorOr<IReadOnlyDictionary<string, SourcePrices>>> FindPricesAsync(
        IReadOnlyList<string> symbols,
        CancellationToken ct
    );

    /// <summary>
    /// Reads the part from the address of one of the vendor's product pages, as numbers for <see cref="FindAsync"/>.
    /// There can be several ways to read it. Empty if the address isn't such a page.
    /// </summary>
    IReadOnlyList<string> ReadLink(string? link);
}

/// <summary>A part that a vendor sells. The stock quantity is left empty, because only the user knows it.</summary>
/// <param name="Number">The requested number that this part answers, as it was requested.</param>
public sealed record SourcePart(string Number, PartInput Part, SourcePrices? Prices);

/// <summary>What a vendor asks for one piece, which depends on how many you buy.</summary>
public sealed record SourcePrices(string Currency, IReadOnlyList<PriceBreak> Breaks)
{
    /// <summary>The price for a number of pieces. Below the smallest amount, that amount's price counts.</summary>
    public decimal? For(int quantity) =>
        (
            Breaks.Where(b => b.From <= quantity).MaxBy(b => b.From) ?? Breaks.MinBy(b => b.From)
        )?.UnitPrice;
}

/// <param name="From">The smallest number of pieces that has this price.</param>
public sealed record PriceBreak(decimal From, decimal UnitPrice);
