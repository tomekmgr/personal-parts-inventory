namespace Ppi.Domain.Repositories;

public interface IPhaseSettingsRepository
{
    /// <summary>Null if the user never saved them. <see cref="PhaseSettings.CreateDefault"/> counts then.</summary>
    Task<PhaseSettings?> FindAsync(CancellationToken ct);

    void Add(PhaseSettings settings);
}
