using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Projects;

/// <summary>Deletes a project. Its parts stay in the inventory.</summary>
public sealed record DeleteProjectCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeleteProjectCommandHandler(IProjectRepository projects, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteProjectCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeleteProjectCommand command,
        CancellationToken ct
    )
    {
        if (await projects.FindAsync(command.Id, ct) is not { } project)
        {
            return ProjectErrors.NotFound;
        }

        projects.Remove(project);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
