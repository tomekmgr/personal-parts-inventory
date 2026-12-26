using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Finished;

/// <summary>
/// Puts all finished boards of a run in stock that aren't there yet, such as those that were built before
/// the app kept them.
/// </summary>
public sealed record StockFinishedBoardsCommand(Guid RunId) : ICommand<Updated>;

public sealed class StockFinishedBoardsCommandHandler(
    IAssemblyRunRepository runs,
    FinishedStock finished,
    IUnitOfWork unitOfWork
) : ICommandHandler<StockFinishedBoardsCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        StockFinishedBoardsCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        await finished.AddMissingAsync(run, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
