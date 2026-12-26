using Ppi.Application.Abstractions;
using Ppi.Domain;

namespace Ppi.Application.Settings;

/// <param name="IncludeVat">Whether all prices in the app are with VAT.</param>
/// <param name="VatRate">The user's VAT rate in percent. Always set if prices are without VAT.</param>
public sealed record PriceSettingsDto(bool IncludeVat, decimal? VatRate)
{
    public static PriceSettingsDto From(PriceSettings settings) =>
        new(settings.IncludeVat, settings.VatRate);
}

public sealed record GetPriceSettingsQuery : IQuery<PriceSettingsDto>;
