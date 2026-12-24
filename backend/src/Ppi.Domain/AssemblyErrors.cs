using ErrorOr;

namespace Ppi.Domain;

public static class AssemblyErrors
{
    public static Error RunNotFound { get; } =
        Error.NotFound("AssemblyRun.NotFound", "This assembly run no longer exists.");

    public static Error BoardsOutOfRange { get; } =
        Error.Validation(
            "AssemblyRun.BoardsOutOfRange",
            $"A run can have between 1 and {AssemblyLimits.Boards} boards."
        );

    public static Error StepsOutOfRange { get; } =
        Error.Validation(
            "AssemblyRun.StepsOutOfRange",
            $"A run needs between 1 and {AssemblyLimits.Steps} steps."
        );

    public static Error DrawingLength { get; } =
        Error.Validation(
            "AssemblyRun.DrawingLength",
            "The picture of the board is empty or too large to save."
        );

    public static Error StepNotFound { get; } =
        Error.NotFound("AssemblyRun.StepNotFound", "This step is not part of the run.");

    public static Error NotASubstitute { get; } =
        Error.Conflict(
            "AssemblyRun.NotASubstitute",
            "These parts can't replace each other. Mark them as substitutes first."
        );

    public static Error BoardNotFound { get; } =
        Error.NotFound("AssemblyRun.BoardNotFound", "This board is not part of the run.");

    public static Error BoardSetAside { get; } =
        Error.Conflict(
            "AssemblyRun.BoardSetAside",
            "This board is set aside. Mark it as working before you go on with it."
        );

    public static Error StepsDontMatch { get; } =
        Error.Validation(
            "AssemblyRun.StepsDontMatch",
            "The new order must list every step of the run once. Reload the page, then try again."
        );

    public static Error SessionUnknown { get; } =
        Error.Validation("AssemblyRun.SessionUnknown", "The session must be top or bottom.");

    public static Error BoardStatusUnknown { get; } =
        Error.Validation("AssemblyRun.BoardStatusUnknown", "Choose the result of the test.");
}
