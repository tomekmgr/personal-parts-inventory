using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Spending;

/// <summary>Deletes money that was spent on something other than parts.</summary>
public sealed record DeleteExpenseCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeleteExpenseCommandHandler(IExpenseRepository expenses, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteExpenseCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeleteExpenseCommand command,
        CancellationToken ct
    )
    {
        if (await expenses.FindAsync(command.Id, ct) is not { } expense)
        {
            return SpendingErrors.NotFound;
        }

        expenses.Remove(expense);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
