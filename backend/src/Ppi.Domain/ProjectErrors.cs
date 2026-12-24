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
