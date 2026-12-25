namespace Ppi.Domain;

/// <summary>What a user enters about a part. <see cref="Part"/> checks it.</summary>
/// <param name="AverageCost">What one piece in stock cost. Null to estimate it from the vendors' prices.</param>
public sealed record PartDetails(
    string? Name,
    int? QuantityInStock,
    string? ManufacturerPartNumber = null,
    string? Manufacturer = null,
    string? Category = null,
    string? Package = null,
    string? Location = null,
    string? Notes = null,
    decimal? AverageCost = null,
    string? CostCurrency = null
);
