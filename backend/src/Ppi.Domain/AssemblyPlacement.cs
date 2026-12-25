namespace Ppi.Domain;

/// <summary>Records that a step is done on one board.</summary>
public sealed class AssemblyPlacement
{
    // For EF Core.
    private AssemblyPlacement() { }

    public Guid StepId { get; private set; }
    public int Board { get; private set; }

    /// <summary>
    /// The part that was used, which can be another one on each board. Null if the step had none, or it was deleted.
    /// </summary>
    public Guid? PartId { get; private set; }
    public Part? Part { get; private set; }

    /// <summary>
    /// How many pieces came out of stock. Less than the step needs if the stock count was too low.
    /// </summary>
    public int Taken { get; private set; }

    /// <summary>
    /// What one piece cost on average when it was placed. It never changes, so that later prices don't
    /// change what a build cost. Null if it wasn't known.
    /// </summary>
    public decimal? UnitCost { get; private set; }
    public string? Currency { get; private set; }
    public bool CostIsEstimated { get; private set; }
    public Cost? Cost => UnitCost is { } amount ? new(amount, Currency!, CostIsEstimated) : null;

    internal static AssemblyPlacement Create(Guid stepId, int board, Part? part, int taken)
    {
        var cost = part?.Cost;
        return new()
        {
            StepId = stepId,
            Board = board,
            PartId = part?.Id,
            Part = part,
            Taken = taken,
            UnitCost = cost?.Amount,
            Currency = cost?.Currency,
            CostIsEstimated = cost?.IsEstimated ?? false,
        };
    }
}
