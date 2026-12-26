using System.Text.Json.Serialization;
using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Finished;

/// <param name="Note">Such as who got it.</param>
public sealed record LeaveInput(
    [property: JsonConverter(typeof(JsonStringEnumConverter<LeaveReason>))] LeaveReason? Reason,
    DateOnly? Date,
    string? Note
);

/// <summary>Takes a board out of stock without a sale, such as one that was given away.</summary>
public sealed record TakeOutFinishedBoardCommand(Guid Id, LeaveInput Leave) : ICommand<Updated>;

public sealed class TakeOutFinishedBoardCommandHandler(
    IFinishedBoardRepository boards,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<TakeOutFinishedBoardCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        TakeOutFinishedBoardCommand command,
        CancellationToken ct
    )
    {
        if (await boards.FindAsync(command.Id, ct) is not { } board)
        {
            return FinishedBoardErrors.NotFound;
        }

        var (reason, date, note) = command.Leave;
        var left = board.Leave(reason, date, note, clock.GetUtcNow());
        if (left.IsError)
        {
            return left.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
