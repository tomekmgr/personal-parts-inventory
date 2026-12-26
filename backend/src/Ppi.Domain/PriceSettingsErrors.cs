using ErrorOr;

namespace Ppi.Domain;

public static class PriceSettingsErrors
{
    public static Error VatRateRequired { get; } =
        Error.Validation(
            "PriceSettings.VatRateRequired",
            "Enter your VAT rate, so that the app can take VAT off."
        );

    public static Error VatRateOutOfRange { get; } =
        Error.Validation(
            "PriceSettings.VatRateOutOfRange",
            "The VAT rate must be between 0 and 100."
        );
}
