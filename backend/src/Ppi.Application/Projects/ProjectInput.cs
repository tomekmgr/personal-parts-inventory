using ErrorOr;
using Ppi.Application.Assembly;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Application.Projects;

/// <summary>What a user enters to create a project or to replace one.</summary>
public sealed record ProjectInput
{
    public string? Name { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<ProjectLineInput?>? Lines { get; init; }

    /// <summary>What each board costs besides its parts.</summary>
    public IReadOnlyList<FixedCostInput?>? FixedCosts { get; init; }

    /// <summary>
    /// What new runs start with, in this order. Leave it out if the project has no phases of its own.
    /// That also removes the mount order that was saved from a run.
    /// </summary>
    public IReadOnlyList<AssemblyPhaseInput?>? Phases { get; init; }

    /// <summary>What one board is sold for. Leave it out if it isn't for sale.</summary>
    public decimal? SellPrice { get; init; }

    /// <summary>A three-letter code, such as EUR. Required with a price.</summary>
    public string? SellCurrency { get; init; }

    internal ErrorOr<Updated> SetPricesOf(Project project, DateTimeOffset now) =>
        project.SetPrices(
            SellPrice,
            SellCurrency,
            [
                .. (FixedCosts ?? []).Select(c => new FixedCostDetails(
                    c?.Name,
                    c?.Amount,
                    c?.Currency
                )),
            ],
            now
        );
}

/// <summary>Something that each board costs besides its parts, such as cables or tubing.</summary>
/// <param name="Amount">What it adds to the cost of one board.</param>
/// <param name="Currency">A three-letter code, such as EUR.</param>
public sealed record FixedCostInput(string? Name, decimal? Amount, string? Currency);

public sealed record ProjectLineInput
{
    public string? References { get; init; }
    public string? Value { get; init; }
    public string? Footprint { get; init; }
    public string? PartNumber { get; init; }

    /// <summary>How many pieces one board needs.</summary>
    public int? Quantity { get; init; }

    /// <summary>How many units each piece takes, such as 6 pins. Needed if the part is itemized.</summary>
    public int? UnitsEach { get; init; }

    /// <summary>The part from the inventory. Leave this and <see cref="NewPart"/> out if there is none yet.</summary>
    public Guid? PartId { get; init; }

    /// <summary>
    /// A part to add to the inventory for this line, with 0 in stock unless it says otherwise.
    /// If the inventory has its manufacturer part number by now, that part is used instead.
    /// </summary>
    public PartInput? NewPart { get; init; }

    internal ProjectLineDetails ToDetails() =>
        new(Quantity, References, Value, Footprint, PartNumber, UnitsEach);
}
