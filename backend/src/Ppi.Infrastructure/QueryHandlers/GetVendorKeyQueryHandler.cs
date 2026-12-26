using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Settings;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetVendorKeyQueryHandler(PpiDbContext db)
    : IQueryHandler<GetVendorKeyQuery, VendorKeyDto>
{
    public async Task<ErrorOr<VendorKeyDto>> HandleAsync(
        GetVendorKeyQuery query,
        CancellationToken ct
    )
    {
        var vendor = Vendor.Normalize(query.Vendor);
        return VendorKeyDto.From(
            await db.ApiKeys.AsNoTracking().FirstOrDefaultAsync(k => k.Service == vendor, ct)
        );
    }
}
