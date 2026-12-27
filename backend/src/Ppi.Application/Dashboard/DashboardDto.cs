using Ppi.Application.Assembly;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Dashboard;

/// <param name="ToOrder">What is missing to finish every run and build every plan, counting each piece in stock only once.</param>
/// <param name="OrderCost">What everything to order will probably cost.</param>
/// <param name="Similar">Parts in stock that could replace a missing one, if the user agrees.</param>
public sealed record DashboardDto(
    IReadOnlyList<DashboardProjectDto> Projects,
    IReadOnlyList<PartToOrderDto> ToOrder,
    CostDto OrderCost,
    IReadOnlyList<SimilarPartDto> Similar
)
{
    /// <summary>
    /// Compares what projects need with what is in stock. Parts that can replace each other count as one,
    /// with all of their stock.
    /// </summary>
    /// <param name="projects">The projects with their lines, in the order to show them.</param>
    /// <param name="parts">The whole inventory, or at least the parts that the projects and runs use.</param>
    /// <param name="runs">The assembly runs of these projects.</param>
    /// <param name="finished">How many finished boards of each project are in stock.</param>
    public static DashboardDto From(
        IReadOnlyCollection<Project> projects,
        IReadOnlyCollection<Part> parts,
        IReadOnlyCollection<AssemblyRun> runs,
        IReadOnlyDictionary<Guid, int>? finished = null
    )
    {
        var byId = parts.ToDictionary(p => p.Id);
        var projectsById = projects.ToDictionary(p => p.Id);
        var runNeeds = runs.SelectMany(run =>
                run.RemainingParts()
                    .SelectMany(
                        need => need,
                        (need, cut) =>
                            (
                                Project: projectsById[run.ProjectId],
                                Part: byId[need.Key],
                                Needed: cut
                            )
                    )
            )
            .ToList();
        // Runs come first: what they still have to place isn't there for new boards.
        var reserved = runNeeds.ToLookup(use => use.Part.PoolId, use => use.Needed);
        var needs = projects.ToDictionary(p => p.Id, p => NeedsOf(p, byId, reserved));

        var toOrder = projects
            .SelectMany(project =>
                needs[project.Id]
                    .SelectMany(need => need.Uses)
                    .SelectMany(
                        use => use.For(project.PlannedQuantity),
                        (use, cut) => (Project: project, use.Part, Needed: cut)
                    )
            )
            .Concat(runNeeds)
            .Where(use => use.Needed.Count > 0)
            .GroupBy(use => use.Part.PoolId)
            .Select(uses =>
            {
                // Of parts that can replace each other, the one that is asked for the most.
                var part = uses.GroupBy(use => use.Part)
                    .OrderByDescending(same => UnitsOf(same.Select(use => use.Needed)))
                    .ThenBy(same => same.Key.Id)
                    .First()
                    .Key;
                var missing = part.PooledStock.Take(uses.Select(use => use.Needed)).Missing;
                return new PartToOrderDto(
                    PartDto.From(part),
                    UnitsOf(uses.Select(use => use.Needed)),
                    missing,
                    CostDto.From([new(part.Id, missing * part.PackSize, part.ReorderCost)]),
                    [.. uses.Select(use => use.Project).Distinct().Select(p => p.Name)]
                );
            })
            .Where(part => part.Missing > 0)
            .OrderBy(part => part.Part.Name)
            .ThenBy(part => part.Part.Id)
            .ToList();
        var shortParts = toOrder.Select(part => byId[part.Part.Id].PoolId).ToHashSet();

        var shown = projects
            .Select(p =>
                DashboardProjectDto.From(
                    p,
                    needs[p.Id],
                    shortParts,
                    finished?.GetValueOrDefault(p.Id) ?? 0
                )
            )
            .ToList();
        var missing = toOrder
            .Select(part => part.Part.Id)
            .Concat(shown.SelectMany(p => p.Missing).Select(part => part.PartId))
            .Distinct()
            .Select(id => byId[id])
            .DistinctBy(part => part.PoolId);

        var orderCost = CostDto.From(
            toOrder.Select(order => new PricedPieces(
                order.Part.Id,
                order.Missing * order.Part.PackSize,
                byId[order.Part.Id].ReorderCost
            ))
        );
        return new(
            shown,
            toOrder,
            orderCost,
            [.. missing.SelectMany(part => FindSimilar(part, parts))]
        );
    }

    private static IEnumerable<SimilarPartDto> FindSimilar(
        Part missing,
        IReadOnlyCollection<Part> parts
    ) =>
        SubstituteDto
            .List(
                parts.Where(p =>
                    p.QuantityInStock > 0
                    && p.PoolId != missing.PoolId
                    && p.PackSize == missing.PackSize
                    && p.Unit == missing.Unit
                    && PartSimilarity.AreAlike(missing.Name, missing.Package, p.Name, p.Package)
                )
            )
            .Select(similar => new SimilarPartDto(SubstituteDto.From(missing), similar));

    /// <summary>Several lines can use the same part or its substitutes, so this adds them up.</summary>
    private static List<PartNeed> NeedsOf(
        Project project,
        Dictionary<Guid, Part> parts,
        ILookup<Guid, Cut> reserved
    ) =>
        [
            .. project
                .Lines.Where(l => l.PartId is not null)
                .GroupBy(l => parts[l.PartId!.Value])
                .Select(lines => new PartUse(
                    lines.Key,
                    [.. lines.Select(l => new Cut(l.UnitsEach, l.Quantity))]
                ))
                .GroupBy(use => use.Part.PoolId)
                .Select(uses => new PartNeed(
                    [
                        .. uses.OrderByDescending(use => UnitsOf(use.PerBoard))
                            .ThenBy(use => use.Part.Id),
                    ],
                    AfterRuns(uses.First().Part.PooledStock.Take(reserved[uses.Key]))
                ))
                .OrderBy(need => need.Part.Name)
                .ThenBy(need => need.Part.Id),
        ];

    /// <summary>Nothing is left for new boards if the runs need more than there is.</summary>
    private static CutStock AfterRuns(CutStock left) =>
        left.Missing > 0 ? CutStock.Of(left.PackSize, 0) : left;

    internal static long UnitsOf(IEnumerable<Cut> cuts) => cuts.Sum(c => c.UnitsEach * c.Count);
}

/// <param name="Finished">How many finished boards are in stock.</param>
/// <param name="Buildable">
/// How many more boards the stock is enough for, if no other plan uses it. Lines without a part
/// aren't counted. Null if no line has a part.
/// </param>
/// <param name="LimitedBy">The parts that run out first.</param>
/// <param name="Missing">What to add to the stock to build the plan, or one board without a plan.</param>
/// <param name="SharedShortage">
/// Parts that are enough for this plan, but not for all the plans that use them.
/// </param>
/// <param name="Substituted">
/// Parts whose own stock isn't enough for the plan, or for one board without a plan, but that have
/// substitutes in stock. The other numbers count those too.
/// </param>
/// <param name="PartsCost">What the parts of one board cost today. Lines without a part aren't counted.</param>
/// <param name="FixedCost">What one board costs besides its parts.</param>
/// <param name="BoardCost">Both together.</param>
/// <param name="PlanCost">The same for all boards of the plan. Empty without a plan.</param>
/// <param name="SellPrice">What one board is sold for. Null if the user didn't say.</param>
/// <param name="Profit">
/// The sell price minus the cost of one board. Less than 0 for a loss. Null without a sell price, or if
/// some of the cost is in another currency. Too high while a price or a part is missing.
/// </param>
/// <param name="PlanProfit">The same for all boards of the plan. Null without a plan.</param>
public sealed record DashboardProjectDto(
    Guid Id,
    string Name,
    int PlannedQuantity,
    int Lines,
    int LinesWithoutPart,
    int Finished,
    long? Buildable,
    IReadOnlyList<string> LimitedBy,
    IReadOnlyList<MissingPartDto> Missing,
    IReadOnlyList<string> SharedShortage,
    IReadOnlyList<SubstitutedPartDto> Substituted,
    CostDto PartsCost,
    CostDto FixedCost,
    CostDto BoardCost,
    CostDto PlanCost,
    MoneyDto? SellPrice,
    MoneyDto? Profit,
    MoneyDto? PlanProfit
)
{
    internal static DashboardProjectDto From(
        Project project,
        IReadOnlyList<PartNeed> needs,
        IReadOnlySet<Guid> shortForAllPlans,
        int finished
    )
    {
        long? buildable = needs.Count == 0 ? null : needs.Min(n => n.Buildable);
        var boards = Math.Max(project.PlannedQuantity, 1);
        var boardCost = CostDto.From([.. PartsOf(needs, 1), .. FixedCostsOf(project, 1)]);
        var planCost = CostDto.From(
            project.PlannedQuantity == 0
                ? []
                :
                [
                    .. PartsOf(needs, project.PlannedQuantity),
                    .. FixedCostsOf(project, project.PlannedQuantity),
                ]
        );
        var sellPrice = project.SellPrice is { } amount
            ? new MoneyDto(amount, project.SellCurrency!)
            : null;
        return new(
            project.Id,
            project.Name,
            project.PlannedQuantity,
            project.Lines.Count,
            project.Lines.Count(l => l.PartId is null),
            finished,
            buildable,
            [.. needs.Where(n => n.Buildable == buildable).Select(n => n.Part.Name)],
            [
                .. needs
                    .Where(n => n.MissingFor(boards) > 0)
                    .Select(n => new MissingPartDto(
                        n.Part.Id,
                        n.Part.Name,
                        DashboardDto.UnitsOf(n.For(boards)),
                        n.Available.Units,
                        n.MissingFor(boards),
                        n.Part.PackSize,
                        n.Part.Unit
                    )),
            ],
            [
                .. needs
                    .Where(n =>
                        project.PlannedQuantity > 0
                        && n.MissingFor(boards) <= 0
                        && shortForAllPlans.Contains(n.Part.PoolId)
                    )
                    .Select(n => n.Part.Name),
            ],
            [
                .. needs
                    .SelectMany(n => n.Uses)
                    .Where(use => use.Part.Stock.Take(use.For(boards)).Missing > 0)
                    .Select(use => new SubstitutedPartDto(
                        SubstituteDto.From(use.Part),
                        [.. SubstituteDto.ListFor(use.Part).Where(s => s.QuantityInStock > 0)]
                    ))
                    .Where(part => part.Substitutes.Count > 0),
            ],
            CostDto.From(PartsOf(needs, 1)),
            CostDto.From(FixedCostsOf(project, 1)),
            boardCost,
            planCost,
            sellPrice,
            ProfitOf(sellPrice, 1, boardCost),
            ProfitOf(sellPrice, project.PlannedQuantity, planCost)
        );
    }

    private static IEnumerable<PricedPieces> PartsOf(IReadOnlyList<PartNeed> needs, int boards) =>
        needs
            .SelectMany(n => n.Uses)
            .SelectMany(
                use => use.For(boards),
                (use, cut) =>
                    new PricedPieces(use.Part.Id, cut.Count, use.Part.CostOf(cut.UnitsEach))
            );

    private static IEnumerable<PricedPieces> FixedCostsOf(Project project, int boards) =>
        project.FixedCosts.Select(c => new PricedPieces(
            c.Id,
            boards,
            new(c.Amount, c.Currency, IsEstimated: false)
        ));

    private static MoneyDto? ProfitOf(MoneyDto? sellPrice, int boards, CostDto cost) =>
        sellPrice is null
        || cost.Totals.Count == 0
        || cost.Totals.Any(t => t.Currency != sellPrice.Currency)
            ? null
            : sellPrice with
            {
                Amount = sellPrice.Amount * boards - cost.Totals.Sum(t => t.Amount),
            };
}

public sealed record SubstitutedPartDto(
    SubstituteDto Part,
    IReadOnlyList<SubstituteDto> Substitutes
);

/// <param name="Missing">The part that a project needs.</param>
/// <param name="Similar">A part in stock that seems to have the same parameters.</param>
public sealed record SimilarPartDto(SubstituteDto Missing, SubstituteDto Similar);

/// <param name="Needed">In pieces, or in units if the part is itemized. So is what is available.</param>
/// <param name="Available">What is in stock, with substitutes and without the pieces that assembly runs still need.</param>
/// <param name="Missing">How many to buy. One of an itemized part gives as many units as the pack size says.</param>
public sealed record MissingPartDto(
    Guid PartId,
    string Name,
    long Needed,
    long Available,
    long Missing,
    int PackSize,
    string? Unit
);

/// <param name="Needed">In pieces, or in units if the part is itemized.</param>
/// <param name="Missing">How many to buy. One of an itemized part gives as many units as the pack size says.</param>
/// <param name="Cost">What the missing pieces will probably cost.</param>
/// <param name="Projects">The names of the projects that need the part for a run or a plan.</param>
public sealed record PartToOrderDto(
    PartDto Part,
    long Needed,
    long Missing,
    CostDto Cost,
    IReadOnlyList<string> Projects
);

/// <summary>The pieces of a part that one board needs, over all lines of the project.</summary>
internal sealed record PartUse(Part Part, IReadOnlyList<Cut> PerBoard)
{
    public IEnumerable<Cut> For(int boards) =>
        PerBoard.Select(cut => cut with { Count = cut.Count * boards });
}

/// <summary>What one board needs of parts that can replace each other. Usually that is one part.</summary>
/// <param name="Uses">The parts that the project asks for, the most needed one first.</param>
/// <param name="Available">What is in stock of all of them and their substitutes, without the pieces that assembly runs still need.</param>
internal sealed record PartNeed(IReadOnlyList<PartUse> Uses, CutStock Available)
{
    public Part Part => Uses[0].Part;

    public long Buildable { get; } = Available.TimesFor([.. Uses.SelectMany(use => use.PerBoard)]);

    public IEnumerable<Cut> For(int boards) => Uses.SelectMany(use => use.For(boards));

    public long MissingFor(int boards) => Available.Take(For(boards)).Missing;
}
