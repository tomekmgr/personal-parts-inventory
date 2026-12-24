using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Dashboard;

/// <param name="ToOrder">What is missing to build every plan, counting each piece in stock only once.</param>
public sealed record DashboardDto(
    IReadOnlyList<DashboardProjectDto> Projects,
    IReadOnlyList<PartToOrderDto> ToOrder
)
{
    /// <summary>Compares what projects need with what is in stock.</summary>
    /// <param name="projects">The projects with their lines, in the order to show them.</param>
    /// <param name="parts">At least the parts that the projects use.</param>
    public static DashboardDto From(
        IReadOnlyCollection<Project> projects,
        IReadOnlyCollection<Part> parts
    )
    {
        var byId = parts.ToDictionary(p => p.Id);
        var needs = projects.ToDictionary(p => p.Id, p => NeedsOf(p, byId));

        var toOrder = projects
            .SelectMany(project =>
                needs[project.Id]
                    .Select(need => (Project: project, need.Part, Needed: need.For(project)))
            )
            .Where(use => use.Needed > 0)
            .GroupBy(use => use.Part)
            .Select(uses =>
            {
                var needed = uses.Sum(use => use.Needed);
                return new PartToOrderDto(
                    PartDto.From(uses.Key),
                    needed,
                    needed - uses.Key.QuantityInStock,
                    [.. uses.Select(use => use.Project.Name)]
                );
            })
            .Where(part => part.Missing > 0)
            .OrderBy(part => part.Part.Name)
            .ThenBy(part => part.Part.Id)
            .ToList();
        var shortParts = toOrder.Select(part => part.Part.Id).ToHashSet();

        return new(
            [.. projects.Select(p => DashboardProjectDto.From(p, needs[p.Id], shortParts))],
            toOrder
        );
    }

    /// <summary>Several lines can use the same part, so this adds them up.</summary>
    private static List<PartNeed> NeedsOf(Project project, Dictionary<Guid, Part> parts) =>
        [
            .. project
                .Lines.Where(l => l.PartId is not null)
                .GroupBy(l => l.PartId!.Value)
                .Select(lines => new PartNeed(parts[lines.Key], lines.Sum(l => (long)l.Quantity)))
                .OrderBy(need => need.Part.Name)
                .ThenBy(need => need.Part.Id),
        ];
}

/// <param name="Buildable">
/// How many boards the stock is enough for, if no other project uses it. Lines without a part
/// aren't counted. Null if no line has a part.
/// </param>
/// <param name="LimitedBy">The parts that run out first.</param>
/// <param name="Missing">What to add to the stock to build the plan, or one board without a plan.</param>
/// <param name="SharedShortage">
/// Parts that are enough for this plan, but not for all the plans that use them.
/// </param>
public sealed record DashboardProjectDto(
    Guid Id,
    string Name,
    int PlannedQuantity,
    int Lines,
    int LinesWithoutPart,
    long? Buildable,
    IReadOnlyList<string> LimitedBy,
    IReadOnlyList<MissingPartDto> Missing,
    IReadOnlyList<string> SharedShortage
)
{
    internal static DashboardProjectDto From(
        Project project,
        IReadOnlyList<PartNeed> needs,
        IReadOnlySet<Guid> shortForAllPlans
    )
    {
        long? buildable = needs.Count == 0 ? null : needs.Min(n => n.Buildable);
        var boards = Math.Max(project.PlannedQuantity, 1);
        return new(
            project.Id,
            project.Name,
            project.PlannedQuantity,
            project.Lines.Count,
            project.Lines.Count(l => l.PartId is null),
            buildable,
            [.. needs.Where(n => n.Buildable == buildable).Select(n => n.Part.Name)],
            [
                .. needs
                    .Where(n => n.MissingFor(boards) > 0)
                    .Select(n => new MissingPartDto(
                        n.Part.Id,
                        n.Part.Name,
                        n.PerBoard * boards,
                        n.Part.QuantityInStock,
                        n.MissingFor(boards)
                    )),
            ],
            [
                .. needs
                    .Where(n =>
                        project.PlannedQuantity > 0
                        && n.MissingFor(boards) <= 0
                        && shortForAllPlans.Contains(n.Part.Id)
                    )
                    .Select(n => n.Part.Name),
            ]
        );
    }
}

public sealed record MissingPartDto(
    Guid PartId,
    string Name,
    long Needed,
    int InStock,
    long Missing
);

/// <param name="Projects">The names of the planned projects that need the part.</param>
public sealed record PartToOrderDto(
    PartDto Part,
    long Needed,
    long Missing,
    IReadOnlyList<string> Projects
);

/// <summary>How many pieces of a part one board needs, over all lines of the project.</summary>
internal sealed record PartNeed(Part Part, long PerBoard)
{
    public long Buildable => Part.QuantityInStock / PerBoard;

    public long For(Project project) => PerBoard * project.PlannedQuantity;

    public long MissingFor(int boards) => PerBoard * boards - Part.QuantityInStock;
}
