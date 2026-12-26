using Ppi.Application.Abstractions;

namespace Ppi.Application.Spending;

/// <param name="Year">Null for the last year that has spending.</param>
public sealed record GetSpendingQuery(int? Year) : IQuery<SpendingDto>;
