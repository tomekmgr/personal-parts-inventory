using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Settings;

/// <summary>Sets the phases for projects that have none of their own. Runs that exist stay as they are.</summary>
public sealed record SavePhaseSettingsCommand(IReadOnlyList<AssemblyPhaseInput?>? Phases)
    : ICommand<PhaseSettingsDto>;

public sealed class SavePhaseSettingsCommandHandler(
    IPhaseSettingsRepository repository,
    IUnitOfWork unitOfWork
) : ICommandHandler<SavePhaseSettingsCommand, PhaseSettingsDto>
{
    public async Task<ErrorOr<PhaseSettingsDto>> HandleAsync(
        SavePhaseSettingsCommand command,
        CancellationToken ct
    )
    {
        var saved = await repository.FindAsync(ct);
        var settings = saved ?? PhaseSettings.CreateDefault();
        var updated = settings.Update(command.Phases.ToDetails());
        if (updated.IsError)
        {
            return updated.Errors;
        }

        if (saved is null)
        {
            repository.Add(settings);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return PhaseSettingsDto.From(settings);
    }
}
