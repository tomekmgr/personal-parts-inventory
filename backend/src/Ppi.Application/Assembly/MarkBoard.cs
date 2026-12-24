using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Records how the test of a board went.</summary>
public sealed record MarkBoardCommand(Guid RunId, int Board, BoardStatus? Status)
    : ICommand<AssemblyRunDto>;

public sealed class MarkBoardCommandHandler(IAssemblyRunRepository runs, IUnitOfWork unitOfWork)
    : ICommandHandler<MarkBoardCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        MarkBoardCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        var marked = run.MarkBoard(command.Board, command.Status);
        if (marked.IsError)
        {
            return marked.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
