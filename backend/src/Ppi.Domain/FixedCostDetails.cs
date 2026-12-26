namespace Ppi.Domain;

/// <summary>What a user enters about a fixed cost. <see cref="FixedCost"/> checks it.</summary>
public sealed record FixedCostDetails(string? Name, decimal? Amount, string? Currency);
