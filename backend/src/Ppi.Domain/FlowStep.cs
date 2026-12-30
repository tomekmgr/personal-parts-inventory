namespace Ppi.Domain;

/// <summary>
/// A step of a <see cref="ProjectFlow"/>. It only says what is mounted when. How many pieces a board needs
/// comes from the project when a run starts.
/// </summary>
public sealed class FlowStep
{
    // For EF Core.
    private FlowStep() { }

    /// <summary>The place of its phase in the phases of the flow, counted from 0.</summary>
    public int Phase { get; private set; }

    /// <summary>The part that the run used. It can be gone from the inventory by now.</summary>
    public Guid? PartId { get; private set; }

    /// <summary>Where the pieces go, such as "C1, C2".</summary>
    public string? References { get; private set; }
    public string? Value { get; private set; }

    internal static FlowStep Create(AssemblyStep step, int phase) =>
        new()
        {
            Phase = phase,
            PartId = step.PartId,
            References = step.References,
            Value = step.Value,
        };
}
