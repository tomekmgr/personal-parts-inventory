using Ppi.Application.Abstractions;

namespace Ppi.Application.Vendors;

public sealed record ListVendorsQuery : IQuery<List<VendorDto>>;
