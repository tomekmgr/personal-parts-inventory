using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Import;

/// <summary>Adds several new parts. Saves all of them, or none if any is invalid or already exists.</summary>
public sealed record ImportPartsCommand(IReadOnlyList<PartInput?>? Parts) : ICommand<List<PartDto>>;

public sealed class ImportPartsCommandHandler(
    IPartRepository parts,
    IVendorRepository vendors,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<ImportPartsCommand, List<PartDto>>
{
    public async Task<ErrorOr<List<PartDto>>> HandleAsync(
        ImportPartsCommand command,
        CancellationToken ct
    )
    {
        var inputs = (command.Parts ?? []).Select(p => p ?? new PartInput()).ToList();
        if (inputs.Count == 0)
        {
            return ImportErrors.NothingToImport;
        }

        if (inputs.Count > ImportErrors.MaxParts)
        {
            return ImportErrors.TooMany;
        }

        var taken = (
            await parts.FindManufacturerPartNumbersAsync(
                [
                    .. inputs
                        .Select(p => Part.NormalizeNumber(p.ManufacturerPartNumber))
                        .OfType<string>(),
                ],
                ct
            )
        ).ToHashSet();

        List<Error> errors = [];
        List<Part> added = [];
        foreach (var input in inputs)
        {
            var number = Part.NormalizeNumber(input.ManufacturerPartNumber);
            if (number is not null && !taken.Add(number))
            {
                errors.Add(ImportErrors.AlreadyInInventory(input.ManufacturerPartNumber!.Trim()));
                continue;
            }

            var created = Part.Create(input.ToDetails(), clock.GetUtcNow());
            if (created.IsError)
            {
                errors.AddRange(created.Errors.Select(e => Label(e, input)));
                continue;
            }

            var part = created.Value;
            var vendorErrors = await part.ReplaceVendorsAsync(input.Vendors, vendors, ct);
            errors.AddRange(vendorErrors.Select(e => Label(e, input)));
            if (vendorErrors.Count == 0)
            {
                // Added right away, so that the next part finds the vendors this one created.
                parts.Add(part);
                added.Add(part);
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return added.ConvertAll(PartDto.From);
    }

    /// <summary>Says which part an error is about.</summary>
    private static Error Label(Error error, PartInput input) =>
        (input.ManufacturerPartNumber ?? input.Name) is { } label
            ? Error.Validation(error.Code, $"{label.Trim()}: {error.Description}")
            : error;
}
