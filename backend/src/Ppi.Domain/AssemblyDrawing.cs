using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// The picture of the board that a run builds. Kept apart from <see cref="AssemblyRun"/>,
/// because it is large and only the browser reads it.
/// </summary>
public sealed class AssemblyDrawing
{
    // For EF Core.
    private AssemblyDrawing() { }

    public Guid RunId { get; private set; }

    /// <summary>The shapes to draw, in the format of the frontend.</summary>
    public string Data { get; private set; } = null!;

    public static ErrorOr<AssemblyDrawing> Create(Guid runId, string? data)
    {
        var drawing = new AssemblyDrawing { RunId = runId };
        var replaced = drawing.Replace(data);
        return replaced.IsError ? replaced.Errors : drawing;
    }

    public ErrorOr<Updated> Replace(string? data)
    {
        if (string.IsNullOrWhiteSpace(data) || data.Length > AssemblyLimits.Drawing)
        {
            return AssemblyErrors.DrawingLength;
        }

        Data = data;
        return Result.Updated;
    }
}
