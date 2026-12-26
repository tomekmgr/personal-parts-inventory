using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Settings;

public sealed record DeleteVendorKeyCommand(string Vendor) : ICommand<Deleted>;

public sealed class DeleteVendorKeyCommandHandler(IApiKeyRepository keys, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteVendorKeyCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(
        DeleteVendorKeyCommand command,
        CancellationToken ct
    )
    {
        if (await keys.FindAsync(Vendor.Normalize(command.Vendor), ct) is { } key)
        {
            keys.Remove(key);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Deleted;
    }
}
