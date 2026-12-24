using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Adds the picture of the board to a run, or replaces it.</summary>
public sealed record SaveDrawingCommand(Guid RunId, string? Data) : ICommand<Updated>;

public sealed class SaveDrawingCommandHandler(IAssemblyRunRepository runs, IUnitOfWork unitOfWork)
    : ICommandHandler<SaveDrawingCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        SaveDrawingCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        if (await runs.FindDrawingAsync(run.Id, ct) is { } drawing)
        {
            var replaced = drawing.Replace(command.Data);
            if (replaced.IsError)
            {
                return replaced.Errors;
            }
        }
        else
        {
            var created = AssemblyDrawing.Create(run.Id, command.Data);
            if (created.IsError)
            {
                return created.Errors;
            }

            runs.AddDrawing(created.Value);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
