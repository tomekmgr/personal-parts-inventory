namespace Ppi.Domain;

/// <summary>One of the boards that are built in a run.</summary>
public sealed class AssemblyBoard
{
    // For EF Core.
    private AssemblyBoard() { }

    public Guid RunId { get; private set; }

    /// <summary>Counts from 1.</summary>
    public int Number { get; private set; }
    public BoardStatus Status { get; private set; }

    internal static AssemblyBoard Create(Guid runId, int number) =>
        new() { RunId = runId, Number = number };

    internal void Mark(BoardStatus status) => Status = status;
}
