using ErrorOr;

namespace Ppi.Domain;

/// <summary>What one piece costs. The app never converts between currencies.</summary>
/// <param name="Currency">A three-letter code, such as EUR.</param>
public sealed record Price(decimal Amount, string Currency)
{
    /// <summary>How many digits after the decimal point are kept. Small parts cost fractions of a cent.</summary>
    public const int Decimals = 6;

    /// <summary>Reads what a user enters. Null if there is no amount.</summary>
    public static ErrorOr<Price?> Create(decimal? amount, string? currency)
    {
        var cleanCurrency = CleanCurrency(currency);
        List<Error> errors = [];
        Check(errors, amount, cleanCurrency);
        if (errors.Count > 0)
        {
            return errors;
        }

        return amount is null ? (Price?)null : new Price(Round(amount.Value), cleanCurrency!);
    }

    internal static string? CleanCurrency(string? currency) =>
        Text.Clean(currency)?.ToUpperInvariant();

    internal static decimal Round(decimal amount) =>
        Math.Round(amount, Decimals, MidpointRounding.AwayFromZero);

    internal static void Check(List<Error> errors, decimal? amount, string? cleanCurrency)
    {
        if (amount is < 0 or > PartLimits.UnitPrice)
        {
            errors.Add(PartVendorErrors.UnitPriceOutOfRange);
        }

        if (cleanCurrency is null)
        {
            if (amount is not null)
            {
                errors.Add(PartVendorErrors.CurrencyRequired);
            }
        }
        else if (cleanCurrency.Length != 3 || !cleanCurrency.All(char.IsAsciiLetterUpper))
        {
            errors.Add(PartVendorErrors.CurrencyInvalid);
        }
    }
}
