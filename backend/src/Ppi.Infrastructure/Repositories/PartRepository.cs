using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal class PartRepository(PpiDbContext db) : IPartRepository
{
    private IQueryable<Part> PartsWithVendors => db.Parts.Include(p => p.Vendors).ThenInclude(v => v.Vendor);

    public async Task<IReadOnlyList<Part>> SearchAsync(string? search, CancellationToken cancellationToken)
    {
        var query = PartsWithVendors.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Name, pattern, "\\")
                || EF.Functions.ILike(p.ManufacturerPartNumber!, pattern, "\\")
                || EF.Functions.ILike(p.Manufacturer!, pattern, "\\")
                || EF.Functions.ILike(p.Category!, pattern, "\\")
                || EF.Functions.ILike(p.Package!, pattern, "\\")
                || EF.Functions.ILike(p.Location!, pattern, "\\")
                || p.Vendors.Any(v =>
                    EF.Functions.ILike(v.Vendor.Name, pattern, "\\")
                    || EF.Functions.ILike(v.Sku!, pattern, "\\")));
        }

        return await query.OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(cancellationToken);
    }

    public Task<Part?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        PartsWithVendors.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public void Add(Part part) => db.Parts.Add(part);

    public void Remove(Part part) => db.Parts.Remove(part);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
