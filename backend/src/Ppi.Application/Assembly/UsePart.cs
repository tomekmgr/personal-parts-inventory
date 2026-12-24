using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Uses a substitute for the boards on which a step is still open.</summary>
public sealed record UsePartCommand(Guid RunId, Guid StepId, Guid PartId)
    : ICommand<AssemblyRunDto>;

public sealed class UsePartCommandHandler(
    IAssemblyRunRepository runs,
    IPartRepository parts,
    IUnitOfWork unitOfWork
) : ICommandHandler<UsePartCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        UsePartCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        if (await parts.FindAsync(command.PartId, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        var changed = run.UsePart(command.StepId, part);
        if (changed.IsError)
        {
            return changed.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
