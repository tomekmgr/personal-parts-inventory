using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;

namespace Ppi.Application.Settings;

/// <param name="Phases">What the first run of a project starts with, if the project has no phases of its own.</param>
public sealed record PhaseSettingsDto(IReadOnlyList<DefaultPhaseDto> Phases)
{
    public static PhaseSettingsDto From(PhaseSettings settings) =>
        new([.. settings.Phases.Select(DefaultPhaseDto.From)]);
}

public sealed record GetPhaseSettingsQuery : IQuery<PhaseSettingsDto>;
