using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Settings;

/// <summary>Chooses between prices with and without VAT. Prices that are already saved stay as they are.</summary>
public sealed record SavePriceSettingsCommand(bool IncludeVat, decimal? VatRate)
    : ICommand<PriceSettingsDto>;

public sealed class SavePriceSettingsCommandHandler(
    IPriceSettingsRepository repository,
    IUnitOfWork unitOfWork
) : ICommandHandler<SavePriceSettingsCommand, PriceSettingsDto>
{
    public async Task<ErrorOr<PriceSettingsDto>> HandleAsync(
        SavePriceSettingsCommand command,
        CancellationToken ct
    )
    {
        var saved = await repository.FindAsync(ct);
        var settings = saved ?? PriceSettings.CreateDefault();
        var updated = settings.Update(command.IncludeVat, command.VatRate);
        if (updated.IsError)
        {
            return updated.Errors;
        }

        if (saved is null)
        {
            repository.Add(settings);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return PriceSettingsDto.From(settings);
    }
}
