using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <summary>What the placed parts cost together.</summary>
/// <param name="Totals">One total for each currency, because the app doesn't convert between them.</param>
/// <param name="IsEstimated">Whether some prices are estimates.</param>
/// <param name="StepsWithoutPrice">How many steps used parts whose price isn't known. The totals leave them out.</param>
public sealed record CostDto(
    IReadOnlyList<MoneyDto> Totals,
    bool IsEstimated,
    int StepsWithoutPrice
)
{
    public static CostDto From(IEnumerable<PlacedPieces> placed)
    {
        var pieces = placed.ToList();
        return new(
            [
                .. pieces
                    .Where(p => p.Cost is not null)
                    .GroupBy(p => p.Cost!.Currency)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new MoneyDto(g.Sum(p => p.Quantity * p.Cost!.Amount), g.Key)),
            ],
            pieces.Any(p => p.Cost is { IsEstimated: true }),
            pieces.Where(p => p.Cost is null).Select(p => p.StepId).Distinct().Count()
        );
    }
}

public sealed record MoneyDto(decimal Amount, string Currency);

/// <summary>The pieces of one step on one board.</summary>
/// <param name="Cost">What one piece cost. Null if it isn't known.</param>
public sealed record PlacedPieces(Guid StepId, int Quantity, Cost? Cost);
