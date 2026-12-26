namespace Ppi.Domain;

/// <summary>What happens in a phase of an assembly run.</summary>
public enum PhaseKind
{
    /// <summary>Mounts parts, and shows the top side of the board.</summary>
    Top,

    /// <summary>Mounts parts, and shows the bottom side of the board.</summary>
    Bottom,

    /// <summary>Checks each board. It has no steps.</summary>
    Test,

    /// <summary>Anything else, such as packaging. Without steps, the user marks it as done on each board.</summary>
    Other,
}
