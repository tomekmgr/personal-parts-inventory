using ErrorOr;

namespace Ppi.Domain;

public static class PartErrors
{
    public static Error NameRequired { get; } =
        Error.Validation("Part.NameRequired", "Enter a name.");

    public static Error QuantityNegative { get; } =
        Error.Validation("Part.QuantityNegative", "The quantity in stock can't be negative.");

    public static Error VendorRepeated(string vendorName) =>
        Error.Conflict(
            "Part.VendorRepeated",
            $"{vendorName} is listed twice. Give each entry a different SKU, or remove one."
        );
}
