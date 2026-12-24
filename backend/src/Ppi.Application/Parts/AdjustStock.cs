using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <param name="Change">How many pieces to add. Negative to remove them.</param>
public sealed record StockChangeInput(int? Change);

public sealed record AdjustStockCommand(Guid Id, int? Change) : ICommand<Updated>;

public sealed class AdjustStockCommandHandler(
    IPartRepository parts,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<AdjustStockCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        AdjustStockCommand command,
        CancellationToken ct
    )
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        var adjusted = part.AdjustStock(command.Change, clock.GetUtcNow());
        if (adjusted.IsError)
        {
            return adjusted.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
