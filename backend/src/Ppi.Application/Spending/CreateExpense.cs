using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Spending;

/// <summary>Adds money that was spent on something other than parts.</summary>
public sealed record CreateExpenseCommand(ExpenseDetails Expense) : ICommand<Success>;

public sealed class CreateExpenseCommandHandler(
    IExpenseRepository expenses,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CreateExpenseCommand, Success>
{
    public async Task<ErrorOr<Success>> HandleAsync(
        CreateExpenseCommand command,
        CancellationToken ct
    )
    {
        var created = Expense.Create(command.Expense, clock.GetUtcNow());
        if (created.IsError)
        {
            return created.Errors;
        }

        expenses.Add(created.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success;
    }
}
