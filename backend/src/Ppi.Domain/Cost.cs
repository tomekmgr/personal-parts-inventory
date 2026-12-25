namespace Ppi.Domain;

/// <summary>What one piece in stock cost, on average.</summary>
/// <param name="IsEstimated">Whether some of the pieces were counted at a price that the user didn't confirm.</param>
public sealed record Cost(decimal Amount, string Currency, bool IsEstimated);
