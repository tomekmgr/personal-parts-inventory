using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Spending;

/// <summary>Deletes what was paid for pieces of a part. Their stock and average cost stay as they are.</summary>
public sealed record DeletePurchaseCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeletePurchaseCommandHandler(
    IPurchaseRepository purchases,
    IUnitOfWork unitOfWork
) : ICommandHandler<DeletePurchaseCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeletePurchaseCommand command,
        CancellationToken ct
    )
    {
        if (await purchases.FindAsync(command.Id, ct) is not { } purchase)
        {
            return SpendingErrors.NotFound;
        }

        purchases.Remove(purchase);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
