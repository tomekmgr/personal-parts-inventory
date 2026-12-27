using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <summary>What pieces cost together.</summary>
/// <param name="Totals">One total for each currency, because the app doesn't convert between them.</param>
/// <param name="IsEstimated">Whether some prices are estimates.</param>
/// <param name="WithoutPrice">How many steps of a run, or parts of a project, have a part whose price isn't known. The totals leave them out.</param>
public sealed record CostDto(IReadOnlyList<MoneyDto> Totals, bool IsEstimated, int WithoutPrice)
{
    public static CostDto From(IEnumerable<PricedPieces> from)
    {
        var pieces = from.ToList();
        return new(
            [
                .. pieces
                    .Where(p => p.Cost is not null)
                    .GroupBy(p => p.Cost!.Currency)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new MoneyDto(g.Sum(p => p.Quantity * p.Cost!.Amount), g.Key)),
            ],
            pieces.Any(p => p.Cost is { IsEstimated: true }),
            pieces.Where(p => p.Cost is null).Select(p => p.PartOrStepId).Distinct().Count()
        );
    }
}

public sealed record MoneyDto(decimal Amount, string Currency);

/// <summary>Pieces of one part, or of one step on one board.</summary>
/// <param name="Cost">What one piece cost. Null if it isn't known.</param>
public sealed record PricedPieces(Guid PartOrStepId, long Quantity, Cost? Cost);

internal static class AssemblyRunCostExtensions
{
    /// <summary>What was placed so far, at the cost it had then.</summary>
    public static IEnumerable<PricedPieces> PlacedPieces(this AssemblyRun run, int? board = null) =>
        run.Steps.SelectMany(s =>
            s.Placements.Where(p => board is null || p.Board == board)
                .Select(p => new PricedPieces(s.Id, s.Quantity, p.Cost))
        );

    /// <summary>What was placed, and what is still to place at today's cost. Boards set aside get no more.</summary>
    public static IEnumerable<PricedPieces> AllPieces(this AssemblyRun run) =>
        run.PlacedPieces()
            .Concat(
                run.Steps.SelectMany(s =>
                    run.Boards.Where(b => !run.IsSetAside(b.Number) && !s.IsPlacedOn(b.Number))
                        .Select(_ => new PricedPieces(
                            s.Id,
                            s.Quantity,
                            s.Part?.CostOf(s.UnitsEach)
                        ))
                )
            );
}
