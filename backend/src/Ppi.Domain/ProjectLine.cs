using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// One line of a project's bill of materials: a part, and how many of it one board needs.
/// Created through <see cref="Project.AddLine"/>, because it can't exist without its project.
/// </summary>
public sealed class ProjectLine
{
    // For EF Core.
    private ProjectLine() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }

    /// <summary>The part from the inventory, or null while the user hasn't chosen one.</summary>
    public Guid? PartId { get; private set; }
    public Part? Part { get; private set; }

    /// <summary>Where the part goes on the board, such as "C1,C2".</summary>
    public string? References { get; private set; }
    public string? Value { get; private set; }
    public string? Footprint { get; private set; }

    /// <summary>The number that the bill of materials asks for. Helps to find the part later.</summary>
    public string? PartNumber { get; private set; }

    /// <summary>How many pieces one board needs.</summary>
    public int Quantity { get; private set; }

    /// <summary>How many units of an itemized part each piece takes, such as 6 pins. Otherwise 1.</summary>
    public int UnitsEach { get; private set; } = 1;

    /// <summary>Keeps the lines in the order the user entered them.</summary>
    public int Position { get; private set; }

    internal static ErrorOr<ProjectLine> Create(
        Guid projectId,
        ProjectLineDetails details,
        Part? part,
        int position
    )
    {
        var line = new ProjectLine
        {
            Id = Guid.CreateVersion7(),
            ProjectId = projectId,
            PartId = part?.Id,
            Part = part,
            References = Text.Clean(details.References),
            Value = Text.Clean(details.Value),
            Footprint = Text.Clean(details.Footprint),
            PartNumber = Text.Clean(details.PartNumber),
            Quantity = details.Quantity ?? 0,
            Position = position,
        };

        List<Error> errors = [];
        if (part?.CheckUnitsEach(details.UnitsEach) is { } unitsEach)
        {
            errors.AddRange(unitsEach.ErrorsOrEmptyList);
            line.UnitsEach = unitsEach.IsError ? 1 : unitsEach.Value;
        }

        if (part is null && (line.References ?? line.Value ?? line.PartNumber) is null)
        {
            errors.Add(ProjectErrors.LineEmpty);
        }

        if (line.Quantity is < 1 or > ProjectLimits.Quantity)
        {
            errors.Add(ProjectErrors.LineQuantityOutOfRange);
        }

        Text.CheckLength(
            errors,
            line.References,
            ProjectLimits.References,
            "ProjectLine.References",
            "list of references"
        );
        Text.CheckLength(errors, line.Value, ProjectLimits.LineText, "ProjectLine.Value", "value");
        Text.CheckLength(
            errors,
            line.Footprint,
            ProjectLimits.LineText,
            "ProjectLine.Footprint",
            "footprint"
        );
        Text.CheckLength(
            errors,
            line.PartNumber,
            ProjectLimits.LineText,
            "ProjectLine.PartNumber",
            "part number"
        );
        return errors.Count > 0 ? errors : line;
    }

    /// <summary>
    /// Follows a change of how the part is itemized. Without a number, the line keeps its own if that is
    /// still possible, or else takes a whole one as it was bought.
    /// </summary>
    /// <param name="wasItemized">Whether the part was itemized before the change.</param>
    public ErrorOr<Updated> ChangeUnitsEach(int? unitsEach, bool wasItemized)
    {
        var packSize = Part!.PackSize;
        var kept = wasItemized && UnitsEach <= packSize ? UnitsEach : packSize;
        var each = Part.CheckUnitsEach(unitsEach ?? kept);
        if (each.IsError)
        {
            return each.Errors;
        }

        UnitsEach = each.Value;
        return Result.Updated;
    }
}
