namespace Ppi.Domain;

/// <summary>Records how a phase went on one board: the result of a test, or that the work is done.</summary>
public sealed class AssemblyCheck
{
    // For EF Core.
    private AssemblyCheck() { }

    public Guid PhaseId { get; private set; }
    public int Board { get; private set; }

    /// <summary>False if the board failed the test. It is then set aside.</summary>
    public bool Passed { get; private set; }
    public DateTimeOffset? CheckedAt { get; private set; }

    internal static AssemblyCheck Create(Guid phaseId, int board) =>
        new() { PhaseId = phaseId, Board = board };

    internal void Record(bool passed, DateTimeOffset now)
    {
        Passed = passed;
        CheckedAt = now;
    }
}
