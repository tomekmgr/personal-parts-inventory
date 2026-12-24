using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Projects;

/// <param name="Quantity">How many boards to build. 0 removes the plan.</param>
public sealed record ProjectPlanInput(int? Quantity);

/// <summary>Sets how many boards of a project the user wants to build. Doesn't change any stock.</summary>
public sealed record PlanProjectCommand(Guid Id, int? Quantity) : ICommand<Updated>;

public sealed class PlanProjectCommandHandler(
    IProjectRepository projects,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<PlanProjectCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        PlanProjectCommand command,
        CancellationToken ct
    )
    {
        if (await projects.FindAsync(command.Id, ct) is not { } project)
        {
            return ProjectErrors.NotFound;
        }

        var planned = project.Plan(command.Quantity, clock.GetUtcNow());
        if (planned.IsError)
        {
            return planned.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
