using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class PartRepository(PpiDbContext db) : IPartRepository
{
    public Task<Part?> FindAsync(Guid id, CancellationToken ct) =>
        db
            .Parts.Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .IncludeSubstitutes()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<string>> FindManufacturerPartNumbersAsync(
        IReadOnlyCollection<string> numbers,
        CancellationToken ct
    ) =>
        db
            .Parts.Select(p => p.ManufacturerPartNumber!.ToUpper())
            .Where(number => numbers.Contains(number))
            .Distinct()
            .ToListAsync(ct);

    public Task<List<Part>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        db.Parts.IncludeSubstitutes().Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    public Task<List<Part>> FindByManufacturerPartNumbersAsync(
        IReadOnlyCollection<string> numbers,
        CancellationToken ct
    ) =>
        db
            .Parts.Where(p => numbers.Contains(p.ManufacturerPartNumber!.ToUpper()))
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);

    public Task<List<Part>> FindSoldByAsync(string vendor, CancellationToken ct) =>
        db
            .Parts.Include(p => p.Vendors)
                .ThenInclude(v => v.Vendor)
            .Where(p => p.Vendors.Any(v => v.Vendor.NormalizedName == vendor))
            .ToListAsync(ct);

    public void Add(Part part) => db.Parts.Add(part);

    public void Remove(Part part) => db.Parts.Remove(part);

    public void Remove(SubstituteGroup group) => db.Remove(group);
}
