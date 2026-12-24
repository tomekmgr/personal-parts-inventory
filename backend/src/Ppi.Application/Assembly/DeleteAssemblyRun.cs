using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Deletes a run. Parts that were placed stay out of stock, because they are on the boards.</summary>
public sealed record DeleteAssemblyRunCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeleteAssemblyRunCommandHandler(
    IAssemblyRunRepository runs,
    IUnitOfWork unitOfWork
) : ICommandHandler<DeleteAssemblyRunCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeleteAssemblyRunCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.Id, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        runs.Remove(run);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
