using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Settings;

public sealed record DeleteTmeKeyCommand : ICommand<Deleted>;

public sealed class DeleteTmeKeyCommandHandler(IApiKeyRepository keys, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteTmeKeyCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeleteTmeKeyCommand command,
        CancellationToken ct
    )
    {
        if (await keys.FindAsync(ApiKey.Tme, ct) is { } key)
        {
            keys.Remove(key);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Deleted;
    }
}
