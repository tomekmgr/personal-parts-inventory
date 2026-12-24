using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

public sealed record DeletePartCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeletePartCommandHandler(
    IPartRepository parts,
    IProjectRepository projects,
    IUnitOfWork unitOfWork
) : ICommandHandler<DeletePartCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(DeletePartCommand command, CancellationToken ct)
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        var usedIn = await projects.FindNamesUsingPartAsync(part.Id, ct);
        if (usedIn.Count > 0)
        {
            return PartErrors.UsedInProjects(usedIn);
        }

        if (part.RemoveFromSubstitutes() is { } emptied)
        {
            parts.Remove(emptied);
        }

        parts.Remove(part);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
