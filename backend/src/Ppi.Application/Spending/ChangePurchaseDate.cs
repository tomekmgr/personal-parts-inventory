using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Spending;

public sealed record PurchaseDateInput(DateOnly? Date);

/// <summary>Corrects the day on which pieces of a part were bought.</summary>
public sealed record ChangePurchaseDateCommand(Guid Id, DateOnly? Date) : ICommand<Updated>;

public sealed class ChangePurchaseDateCommandHandler(
    IPurchaseRepository purchases,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<ChangePurchaseDateCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        ChangePurchaseDateCommand command,
        CancellationToken ct
    )
    {
        if (await purchases.FindAsync(command.Id, ct) is not { } purchase)
        {
            return SpendingErrors.NotFound;
        }

        var changed = purchase.ChangeDate(command.Date, clock.GetUtcNow());
        if (changed.IsError)
        {
            return changed.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return changed;
    }
}
