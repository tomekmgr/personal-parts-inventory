using FluentValidation;
using Ppi.Application.Abstractions;
using Ppi.Domain;

namespace Ppi.Application.Parts;

public class PartService(
    IPartRepository parts,
    IVendorRepository vendors,
    IUnitOfWork unitOfWork,
    IValidator<PartInput> validator,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<PartDto>> SearchAsync(string? search, CancellationToken cancellationToken)
    {
        var found = await parts.SearchAsync(search, cancellationToken);
        return [.. found.Select(PartDto.From)];
    }

    /// <summary>Returns null when the part doesn't exist.</summary>
    public async Task<PartDto?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await parts.FindAsync(id, cancellationToken) is { } part ? PartDto.From(part) : null;

    /// <exception cref="ValidationException">The input breaks a rule.</exception>
    public async Task<PartDto> CreateAsync(PartInput input, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(input, cancellationToken);

        var now = clock.GetUtcNow();
        var part = new Part { Id = Guid.CreateVersion7(), Name = input.Name!, CreatedAt = now };
        await ApplyAsync(part, input, now, cancellationToken);
        parts.Add(part);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PartDto.From(part);
    }

    /// <summary>Returns null when the part doesn't exist.</summary>
    /// <exception cref="ValidationException">The input breaks a rule.</exception>
    public async Task<PartDto?> UpdateAsync(Guid id, PartInput input, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(input, cancellationToken);

        if (await parts.FindAsync(id, cancellationToken) is not { } part)
        {
            return null;
        }

        await ApplyAsync(part, input, clock.GetUtcNow(), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PartDto.From(part);
    }

    /// <summary>Returns false when the part doesn't exist.</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await parts.FindAsync(id, cancellationToken) is not { } part)
        {
            return false;
        }

        parts.Remove(part);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Copies validated input onto a part, creating vendors that don't exist yet.</summary>
    private async Task ApplyAsync(Part part, PartInput input, DateTimeOffset now, CancellationToken cancellationToken)
    {
        part.Name = input.Name!.Trim();
        part.ManufacturerPartNumber = Clean(input.ManufacturerPartNumber);
        part.Manufacturer = Clean(input.Manufacturer);
        part.Category = Clean(input.Category);
        part.Package = Clean(input.Package);
        part.Location = Clean(input.Location);
        part.Notes = Clean(input.Notes);
        part.QuantityInStock = input.QuantityInStock!.Value;
        part.UpdatedAt = now;

        var names = input.Vendors.Select(v => Vendor.Normalize(v.VendorName!)).Distinct().ToList();
        var known = (await vendors.FindByNormalizedNamesAsync(names, cancellationToken))
            .ToDictionary(v => v.NormalizedName);

        part.Vendors.Clear();
        foreach (var (position, entry) in input.Vendors.Index())
        {
            var normalizedName = Vendor.Normalize(entry.VendorName!);
            if (!known.TryGetValue(normalizedName, out var vendor))
            {
                vendor = new Vendor
                {
                    Id = Guid.CreateVersion7(),
                    Name = entry.VendorName!.Trim(),
                    NormalizedName = normalizedName,
                };
                known.Add(normalizedName, vendor);
            }

            part.Vendors.Add(new PartVendor
            {
                Id = Guid.CreateVersion7(),
                PartId = part.Id,
                VendorId = vendor.Id,
                Vendor = vendor,
                Sku = Clean(entry.Sku),
                Url = Clean(entry.Url),
                UnitPrice = entry.UnitPrice,
                Currency = Clean(entry.Currency)?.ToUpperInvariant(),
                Position = position,
            });
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
