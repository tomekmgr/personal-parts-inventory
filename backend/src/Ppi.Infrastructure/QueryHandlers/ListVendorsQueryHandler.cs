using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Vendors;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class ListVendorsQueryHandler(PpiDbContext db)
    : IQueryHandler<ListVendorsQuery, List<VendorDto>>
{
    public async Task<ErrorOr<List<VendorDto>>> HandleAsync(
        ListVendorsQuery query,
        CancellationToken ct
    ) =>
        await db
            .Vendors.OrderBy(v => v.NormalizedName)
            .Select(v => new VendorDto(v.Id, v.Name))
            .ToListAsync(ct);
}
