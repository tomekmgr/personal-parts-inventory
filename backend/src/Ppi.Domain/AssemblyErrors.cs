using ErrorOr;

namespace Ppi.Domain;

public static class AssemblyErrors
{
    public static Error RunNotFound { get; } =
        Error.NotFound("AssemblyRun.NotFound", "This assembly run no longer exists.");

    public static Error RunOfAnotherProject { get; } =
        Error.Validation(
            "AssemblyRun.OfAnotherProject",
            "This assembly run builds another project."
        );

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

    public static Error PhasesDontMatch { get; } =
        Error.Validation(
            "AssemblyRun.PhasesDontMatch",
            "The phases of this run have changed. Reload the page, then try again."
        );

    public static Error StepsWithoutPhase { get; } =
        Error.Validation(
            "AssemblyRun.StepsWithoutPhase",
            "Choose another phase for the steps of each phase that you remove."
        );

    public static Error PhasesOutOfRange { get; } =
        Error.Validation(
            "AssemblyRun.PhasesOutOfRange",
            $"A run needs between 1 and {AssemblyLimits.Phases} phases."
        );

    public static Error PhaseNameRequired { get; } =
        Error.Validation("AssemblyRun.PhaseNameRequired", "Enter a name for every phase.");

    public static Error PhaseNameRepeated { get; } =
        Error.Validation(
            "AssemblyRun.PhaseNameRepeated",
            "Two phases have the same name. Give each its own name, such as Test 1 and Test 2."
        );

    public static Error PhaseKindUnknown { get; } =
        Error.Validation("AssemblyRun.PhaseKindUnknown", "Choose what kind of phase it is.");

    public static Error OnlyTests { get; } =
        Error.Validation(
            "AssemblyRun.OnlyTests",
            "Add a phase that isn't a test, so that the parts have a place."
        );

    public static Error PhaseUnknown { get; } =
        Error.Validation("AssemblyRun.PhaseUnknown", "Each step must be in a phase of the run.");

    public static Error PhaseTakesNoSteps { get; } =
        Error.Validation("AssemblyRun.PhaseTakesNoSteps", "A test can't have parts to place.");

    public static Error PhaseNotFound { get; } =
        Error.NotFound("AssemblyRun.PhaseNotFound", "This phase is not part of the run.");

    public static Error PhaseHasNoCheck { get; } =
        Error.Validation(
            "AssemblyRun.PhaseHasNoCheck",
            "This phase is done when its parts are placed. You can't mark it yourself."
        );

    public static Error OnlyTestsFail { get; } =
        Error.Validation("AssemblyRun.OnlyTestsFail", "Only a test can set a board aside.");
}
