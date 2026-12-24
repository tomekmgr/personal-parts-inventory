using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

public sealed record CreatePartCommand(PartInput Part) : ICommand<PartDto>;

public sealed class CreatePartCommandHandler(
    IPartRepository parts,
    IVendorRepository vendors,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CreatePartCommand, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(CreatePartCommand command, CancellationToken ct)
    {
        var created = Part.Create(command.Part.ToDetails(), clock.GetUtcNow());
        if (created.IsError)
        {
            return created.Errors;
        }

        var part = created.Value;
        var errors = await part.ReplaceVendorsAsync(command.Part.Vendors, vendors, ct);
        if (errors.Count > 0)
        {
            return errors;
        }

        parts.Add(part);
        await unitOfWork.SaveChangesAsync(ct);
        return PartDto.From(part);
    }
}
