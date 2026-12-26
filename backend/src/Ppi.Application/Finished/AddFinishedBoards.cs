using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Finished;

/// <param name="Cost">What one board cost. Null if the user doesn't know.</param>
/// <param name="Currency">A three-letter code, such as EUR.</param>
public sealed record FinishedBoardsInput(
    Guid ProjectId,
    int? Quantity,
    DateOnly? FinishedOn,
    decimal? Cost,
    string? Currency
);

/// <summary>Puts boards in stock that weren't built in a run.</summary>
public sealed record AddFinishedBoardsCommand(FinishedBoardsInput Boards) : ICommand<Created>;

public sealed class AddFinishedBoardsCommandHandler(
    IProjectRepository projects,
    IFinishedBoardRepository boards,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<AddFinishedBoardsCommand, Created>
{
    public async Task<ErrorOr<Created>> HandleAsync(
        AddFinishedBoardsCommand command,
        CancellationToken ct
    )
    {
        var input = command.Boards;
        if (await projects.FindAsync(input.ProjectId, ct) is not { } project)
        {
            return ProjectErrors.NotFound;
        }

        var created = FinishedBoard.CreateByHand(
            project,
            input.Quantity,
            input.FinishedOn,
            input.Cost,
            input.Currency,
            clock.GetUtcNow()
        );
        if (created.IsError)
        {
            return created.Errors;
        }

        created.Value.ForEach(boards.Add);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Created;
    }
}
