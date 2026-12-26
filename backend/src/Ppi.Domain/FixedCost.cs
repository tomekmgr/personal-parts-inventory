using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Something that each board of a project costs besides its parts, such as cables or tubing.
/// It raises the cost, but isn't in stock and isn't a step of the build.
/// Created through <see cref="Project.SetPrices"/>, because it can't exist without its project.
/// </summary>
public sealed class FixedCost
{
    // For EF Core.
    private FixedCost() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>What it adds to the cost of one board.</summary>
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;

    /// <summary>Keeps the costs in the order the user entered them.</summary>
    public int Position { get; private set; }

    internal static ErrorOr<FixedCost> Create(
        Guid projectId,
        FixedCostDetails details,
        int position
    )
    {
        var name = Text.Clean(details.Name);
        List<Error> errors = [];
        if (name is null)
        {
            errors.Add(ProjectErrors.FixedCostNameRequired);
        }

        Text.CheckLength(errors, name, ProjectLimits.FixedCostName, "FixedCost.Name", "name");
        if (details.Amount is null)
        {
            errors.Add(ProjectErrors.FixedCostAmountRequired);
        }

        var price = Price.Create(details.Amount, details.Currency);
        if (price.IsError)
        {
            errors.AddRange(price.Errors);
        }

        if (errors.Count > 0)
        {
            return errors
                .Select(e => Error.Validation(e.Code, $"{Label(name, position)}: {e.Description}"))
                .ToList();
        }

        return new FixedCost
        {
            Id = Guid.CreateVersion7(),
            ProjectId = projectId,
            Name = name!,
            Amount = price.Value!.Amount,
            Currency = price.Value.Currency,
            Position = position,
        };
    }

    /// <summary>Says which cost an error is about.</summary>
    private static string Label(string? name, int position) =>
        name is null ? $"Fixed cost {position + 1}"
        : name.Length <= 60 ? name
        : $"{name[..60]}…";
}
