using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <summary>Records that a part can't replace any other part. The others can still replace each other.</summary>
public sealed record RemoveSubstituteCommand(Guid PartId) : ICommand<Updated>;

public sealed class RemoveSubstituteCommandHandler(IPartRepository parts, IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveSubstituteCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        RemoveSubstituteCommand command,
        CancellationToken ct
    )
    {
        if (await parts.FindAsync(command.PartId, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        if (part.RemoveFromSubstitutes() is { } emptied)
        {
            parts.Remove(emptied);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
