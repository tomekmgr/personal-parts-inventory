using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Finished;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Records how a test of a board went, or that the work of a phase without parts is done on it.</summary>
/// <param name="Passed">False sets the board aside. Null removes the result.</param>
public sealed record CheckBoardCommand(Guid RunId, Guid PhaseId, int Board, bool? Passed)
    : ICommand<AssemblyRunDto>;

public sealed class CheckBoardCommandHandler(
    IAssemblyRunRepository runs,
    FinishedStock finished,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CheckBoardCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        CheckBoardCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        var finishedBefore = run.FinishedBoards();
        var changed = run.Check(command.PhaseId, command.Board, command.Passed, clock.GetUtcNow());
        if (changed.IsError)
        {
            return changed.Errors;
        }

        await finished.UpdateAsync(run, finishedBefore, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
