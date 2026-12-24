using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

public sealed record DeletePartCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeletePartCommandHandler(IPartRepository parts, IUnitOfWork unitOfWork)
    : ICommandHandler<DeletePartCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(DeletePartCommand command, CancellationToken ct)
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        parts.Remove(part);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
