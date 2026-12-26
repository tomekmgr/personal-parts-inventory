using ErrorOr;

namespace Ppi.Domain;

public static class ProjectErrors
{
    public static Error NameRequired { get; } =
        Error.Validation("Project.NameRequired", "Enter the project's name.");

    public static Error NotFound { get; } =
        Error.NotFound("Project.NotFound", "This project no longer exists.");

    public static Error TooManyLines { get; } =
        Error.Validation(
            "Project.TooManyLines",
            $"A project can have at most {ProjectLimits.Lines} lines."
        );

    public static Error PlannedQuantityOutOfRange { get; } =
        Error.Validation(
            "Project.PlannedQuantityOutOfRange",
            $"The number to build must be between 0 and {ProjectLimits.PlannedQuantity:N0}."
        );

    public static Error TooManyFixedCosts { get; } =
        Error.Validation(
            "Project.TooManyFixedCosts",
            $"A project can have at most {ProjectLimits.FixedCosts} fixed costs."
        );

    public static Error FixedCostNameRequired { get; } =
        Error.Validation("FixedCost.NameRequired", "Enter a name.");

    public static Error FixedCostAmountRequired { get; } =
        Error.Validation("FixedCost.AmountRequired", "Enter what it costs per board.");

    public static Error LineEmpty { get; } =
        Error.Validation(
            "ProjectLine.Empty",
            "Choose a part, or enter a reference, value or part number."
        );

    public static Error LineQuantityOutOfRange { get; } =
        Error.Validation(
            "ProjectLine.QuantityOutOfRange",
            $"The quantity per board must be between 1 and {ProjectLimits.Quantity:N0}."
        );
}
