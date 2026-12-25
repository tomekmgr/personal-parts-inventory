using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <param name="Quantity">How many pieces there are.</param>
public sealed record PartCountInput(Guid PartId, int? Quantity);

/// <summary>Sets the stock of several parts to what the user counted. Saves all of them, or none if any is invalid.</summary>
public sealed record CountPartsCommand(IReadOnlyList<PartCountInput>? Counts) : ICommand<Updated>;

public sealed class CountPartsCommandHandler(
    IPartRepository parts,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CountPartsCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(CountPartsCommand command, CancellationToken ct)
    {
        var counts = command.Counts ?? [];
        var byId = (await parts.FindManyAsync([.. counts.Select(c => c.PartId)], ct)).ToDictionary(
            p => p.Id
        );

        List<Error> errors = [];
        foreach (var (partId, quantity) in counts)
        {
            if (!byId.TryGetValue(partId, out var part))
            {
                return PartErrors.NotFound;
            }

            var counted = part.Count(quantity, clock.GetUtcNow());
            if (counted.IsError)
            {
                errors.AddRange(
                    counted.Errors.Select(e =>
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
