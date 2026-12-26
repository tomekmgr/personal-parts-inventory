using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Finished;

/// <summary>Puts a board back in stock that left it without a sale.</summary>
public sealed record PutBackFinishedBoardCommand(Guid Id) : ICommand<Updated>;

public sealed class PutBackFinishedBoardCommandHandler(
    IFinishedBoardRepository boards,
    IUnitOfWork unitOfWork
) : ICommandHandler<PutBackFinishedBoardCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        PutBackFinishedBoardCommand command,
        CancellationToken ct
    )
    {
        if (await boards.FindAsync(command.Id, ct) is not { } board)
        {
            return FinishedBoardErrors.NotFound;
        }

        board.Return();
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
