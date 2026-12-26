using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Settings;

/// <summary>Sets the key for a vendor's catalog, or replaces the one there is.</summary>
public sealed record SaveVendorKeyCommand(string Vendor, string? Token, string? Secret)
    : ICommand<VendorKeyDto>;

public sealed class SaveVendorKeyCommandHandler(
    IApiKeyRepository keys,
    PartSources sources,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<SaveVendorKeyCommand, VendorKeyDto>
{
    public async Task<ErrorOr<VendorKeyDto>> HandleAsync(
        SaveVendorKeyCommand command,
        CancellationToken ct
    )
    {
        var source = sources.Find(command.Vendor);
        if (source.IsError)
        {
            return source.Errors;
        }

        var vendor = source.Value.Vendor;
        var key = await keys.FindAsync(vendor, ct);
        if (key is null)
        {
            var created = ApiKey.Create(vendor, command.Token, command.Secret, clock.GetUtcNow());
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
        return VendorKeyDto.From(key);
    }
}
