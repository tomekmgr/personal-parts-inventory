using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Settings;

/// <summary>Sets the TME key, or replaces the one there is.</summary>
public sealed record SaveTmeKeyCommand(string? Token, string? Secret) : ICommand<TmeKeyDto>;

public sealed class SaveTmeKeyCommandHandler(
    IApiKeyRepository keys,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<SaveTmeKeyCommand, TmeKeyDto>
{
    public async Task<ErrorOr<TmeKeyDto>> HandleAsync(
        SaveTmeKeyCommand command,
        CancellationToken ct
    )
    {
        var key = await keys.FindAsync(ApiKey.Tme, ct);
        if (key is null)
        {
            var created = ApiKey.Create(
                ApiKey.Tme,
                command.Token,
                command.Secret,
                clock.GetUtcNow()
            );
            if (created.IsError)
            {
                return created.Errors;
            }

            key = created.Value;
            keys.Add(key);
        }
        else
        {
            var updated = key.Update(command.Token, command.Secret, clock.GetUtcNow());
            if (updated.IsError)
            {
                return updated.Errors;
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return TmeKeyDto.From(key);
    }
}
