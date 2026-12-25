using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <param name="Amount">What one piece in stock cost. Null to estimate it from the vendors' prices.</param>
public sealed record PartCostInput(Guid PartId, decimal? Amount, string? Currency);

/// <summary>Corrects the average cost of several parts. Saves all of them, or none if any is invalid.</summary>
public sealed record CorrectCostsCommand(IReadOnlyList<PartCostInput>? Costs) : ICommand<Updated>;

public sealed class CorrectCostsCommandHandler(
    IPartRepository parts,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CorrectCostsCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        CorrectCostsCommand command,
        CancellationToken ct
    )
    {
        var costs = command.Costs ?? [];
        var byId = (await parts.FindManyAsync([.. costs.Select(c => c.PartId)], ct)).ToDictionary(
            p => p.Id
        );

        List<Error> errors = [];
        foreach (var (partId, amount, currency) in costs)
        {
            if (!byId.TryGetValue(partId, out var part))
            {
                return PartErrors.NotFound;
            }

            var corrected = part.CorrectCost(amount, currency, clock.GetUtcNow());
            if (corrected.IsError)
            {
                errors.AddRange(
                    corrected.Errors.Select(e =>
                        Error.Validation(e.Code, $"{part.Name}: {e.Description}")
                    )
                );
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
