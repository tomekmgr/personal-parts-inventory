using ErrorOr;

namespace Ppi.Domain;

public static class PartErrors
{
    public static Error NameRequired { get; } =
        Error.Validation("Part.NameRequired", "Enter a name.");

    public static Error NotFound { get; } =
        Error.NotFound("Part.NotFound", "This part no longer exists.");

    public static Error QuantityRequired { get; } =
        Error.Validation("Part.QuantityRequired", "Enter the quantity in stock.");

    public static Error QuantityNegative { get; } =
        Error.Validation("Part.QuantityNegative", "The quantity in stock can't be negative.");

    public static Error SubstituteForItself { get; } =
        Error.Validation("Part.SubstituteForItself", "Choose another part than this one.");

    public static Error PriceRequired { get; } =
        Error.Validation("Part.PriceRequired", "Enter what you paid for one piece.");

    public static Error PackSizeOutOfRange { get; } =
        Error.Validation(
            "Part.PackSizeOutOfRange",
            $"One bought piece must give between 2 and {PartLimits.PackSize:N0}."
        );

    public static Error UnitRequired { get; } =
        Error.Validation("Part.UnitRequired", "Enter what you count, such as pins or cm.");

    public static Error ItemizedWithSubstitutes { get; } =
        Error.Conflict(
            "Part.ItemizedWithSubstitutes",
            "This part has substitutes, which are counted together with it. Remove them first."
        );

    public static Error ItemizedInRun { get; } =
        Error.Conflict(
            "Part.ItemizedInRun",
            "An assembly run uses this part, so this can't change any more. Add another part instead."
        );

    public static Error SubstituteUnitDiffers { get; } =
        Error.Conflict(
            "Part.SubstituteUnitDiffers",
            "These parts are itemized differently, so they can't be counted together."
        );

    public static Error UnitsEachOutOfRange(int packSize, string unit) =>
        Error.Validation(
            "Part.UnitsEachOutOfRange",
            $"Enter how many {unit} each piece needs, between 1 and {packSize:N0}."
        );

    public static Error CostCurrencyDiffers(string currency) =>
        Error.Validation(
            "Part.CostCurrencyDiffers",
            $"The cost of this part is in {currency}. Enter the price in {currency} too."
        );

    public static Error UsedInProjects(IEnumerable<string> projectNames) =>
        Error.Conflict(
            "Part.UsedInProjects",
            $"This part is used in {string.Join(", ", projectNames)}. Choose another part there first."
        );

    public static Error VendorRepeated(string vendorName) =>
        Error.Validation(
            "Part.VendorRepeated",
            $"{vendorName} is listed twice. Give each entry a different SKU, or remove one."
        );
}
