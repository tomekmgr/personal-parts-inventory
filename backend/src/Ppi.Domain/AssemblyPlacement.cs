namespace Ppi.Domain;

/// <summary>Records that a step is done on one board.</summary>
public sealed class AssemblyPlacement
{
    // For EF Core.
    private AssemblyPlacement() { }

    public Guid StepId { get; private set; }
    public int Board { get; private set; }

    /// <summary>
    /// How many pieces came out of stock. Less than the step needs if the stock count was too low.
    /// </summary>
    public int Taken { get; private set; }

    internal static AssemblyPlacement Create(Guid stepId, int board, int taken) =>
        new()
        {
            StepId = stepId,
            Board = board,
            Taken = taken,
        };
}
