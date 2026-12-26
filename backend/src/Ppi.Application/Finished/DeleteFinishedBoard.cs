using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Finished;

/// <summary>Deletes a board from the list, as if it had never been in stock.</summary>
public sealed record DeleteFinishedBoardCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeleteFinishedBoardCommandHandler(
    IFinishedBoardRepository boards,
    IUnitOfWork unitOfWork
) : ICommandHandler<DeleteFinishedBoardCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeleteFinishedBoardCommand command,
        CancellationToken ct
    )
    {
        if (await boards.FindAsync(command.Id, ct) is not { } board)
        {
            return FinishedBoardErrors.NotFound;
        }

        // The sale needs it to know what was sold and what it cost.
        if (board.SaleId is not null)
        {
            return FinishedBoardErrors.Sold;
        }

        boards.Remove(board);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
