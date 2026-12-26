using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Whether the user works with prices with VAT (gross) or without it (net). It holds for all prices, so that
/// they can be compared and added up.
/// </summary>
public sealed class PriceSettings
{
    /// <summary>There is only one row, because the app has one user.</summary>
    public const int OnlyId = 1;

    // For EF Core.
    private PriceSettings() { }

    public int Id { get; private set; } = OnlyId;
    public bool IncludeVat { get; private set; }

    /// <summary>The user's VAT rate in percent, for prices that come without their own rate.</summary>
    public decimal? VatRate { get; private set; }

    /// <summary>What counts until the user chooses: prices with VAT, which is what they pay.</summary>
    public static PriceSettings CreateDefault() => new() { IncludeVat = true };

    /// <summary>Replaces the settings, or changes nothing and returns every rule that the values break.</summary>
    public ErrorOr<Updated> Update(bool includeVat, decimal? vatRate)
    {
        if (vatRate is < 0 or > 100)
        {
            return PriceSettingsErrors.VatRateOutOfRange;
        }

        if (!includeVat && vatRate is null)
        {
            return PriceSettingsErrors.VatRateRequired;
        }

        IncludeVat = includeVat;
        VatRate = vatRate is null ? null : Math.Round(vatRate.Value, 2);
        return Result.Updated;
    }

    /// <summary>
    /// Adds VAT to a price or takes it off, if the user works with the other kind.
    /// Null if that needs a rate and there is none, because a wrong price is worse than no price.
    /// </summary>
    /// <param name="includesVat">Whether the price has VAT in it.</param>
    /// <param name="vatRate">The price's own rate in percent, if known.</param>
    public decimal? Convert(decimal price, bool includesVat, decimal? vatRate)
    {
        if (includesVat == IncludeVat)
        {
            return price;
        }

        if ((vatRate ?? VatRate) is not { } rate)
        {
            return null;
        }

        var factor = 1 + rate / 100;
        return Price.Round(IncludeVat ? price * factor : price / factor);
    }
}
