namespace Ppi.Domain.Repositories;

public interface IPriceSettingsRepository
{
    /// <summary>Null if the user never saved them. <see cref="PriceSettings.CreateDefault"/> counts then.</summary>
    Task<PriceSettings?> FindAsync(CancellationToken ct);

    void Add(PriceSettings settings);
}
