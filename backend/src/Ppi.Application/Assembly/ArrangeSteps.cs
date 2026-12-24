using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Changes the mount order of a run, and which session each step is in.</summary>
public sealed record ArrangeStepsCommand(Guid RunId, IReadOnlyList<MountOrderStepInput> Steps)
    : ICommand<AssemblyRunDto>;

public sealed class ArrangeStepsCommandHandler(IAssemblyRunRepository runs, IUnitOfWork unitOfWork)
    : ICommandHandler<ArrangeStepsCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        ArrangeStepsCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        var arranged = run.Arrange([.. command.Steps.Select(s => (s.Id, s.Session))]);
        if (arranged.IsError)
        {
            return arranged.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
