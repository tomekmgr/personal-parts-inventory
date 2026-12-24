using ErrorOr;

namespace Ppi.Domain;

public static class PartVendorErrors
{
    public static Error UrlNotWeb { get; } =
        Error.Validation("PartVendor.UrlNotWeb", "The link must start with http:// or https://.");

    public static Error UnitPriceOutOfRange { get; } =
        Error.Validation(
            "PartVendor.UnitPriceOutOfRange",
            "The unit price must be between 0 and 999,999,999."
        );

    public static Error CurrencyRequired { get; } =
        Error.Validation("PartVendor.CurrencyRequired", "Enter a currency for the price.");

    public static Error CurrencyInvalid { get; } =
        Error.Validation(
            "PartVendor.CurrencyInvalid",
            "The currency must be a three-letter code, such as EUR."
        );
}
