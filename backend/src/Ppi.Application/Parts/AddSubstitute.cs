using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <summary>Records that two parts can replace each other.</summary>
public sealed record AddSubstituteCommand(Guid PartId, Guid SubstituteId) : ICommand<Updated>;

public sealed class AddSubstituteCommandHandler(IPartRepository parts, IUnitOfWork unitOfWork)
    : ICommandHandler<AddSubstituteCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        AddSubstituteCommand command,
        CancellationToken ct
    )
    {
        if (
            await parts.FindAsync(command.PartId, ct) is not { } part
            || await parts.FindAsync(command.SubstituteId, ct) is not { } substitute
        )
        {
            return PartErrors.NotFound;
        }

        var added = part.AddSubstitute(substitute);
        if (added.IsError)
        {
            return added.Errors;
        }

        if (added.Value is { } emptied)
        {
            parts.Remove(emptied);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
