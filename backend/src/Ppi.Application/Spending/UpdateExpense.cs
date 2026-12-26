using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Spending;

public sealed record UpdateExpenseCommand(Guid Id, ExpenseDetails Expense) : ICommand<Updated>;

public sealed class UpdateExpenseCommandHandler(
    IExpenseRepository expenses,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<UpdateExpenseCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        UpdateExpenseCommand command,
        CancellationToken ct
    )
    {
        if (await expenses.FindAsync(command.Id, ct) is not { } expense)
        {
            return SpendingErrors.NotFound;
        }

        var updated = expense.Update(command.Expense, clock.GetUtcNow());
        if (updated.IsError)
        {
            return updated.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return updated;
    }
}
