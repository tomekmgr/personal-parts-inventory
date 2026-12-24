using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <summary>Replaces a part's details and all its vendors.</summary>
public sealed record UpdatePartCommand(Guid Id, PartInput Part) : ICommand<PartDto>;

public sealed class UpdatePartCommandHandler(
    IPartRepository parts,
    IVendorRepository vendors,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<UpdatePartCommand, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(UpdatePartCommand command, CancellationToken ct)
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        var updated = part.Update(command.Part.ToDetails(), clock.GetUtcNow());
        if (updated.IsError)
        {
            return updated.Errors;
        }

        var errors = await part.ReplaceVendorsAsync(command.Part.Vendors, vendors, ct);
        if (errors.Count > 0)
        {
            return errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return PartDto.From(part);
    }
}
