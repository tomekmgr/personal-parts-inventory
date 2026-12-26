using ErrorOr;
using Ppi.Domain;

namespace Ppi.Application.Import;

/// <summary>The catalogs that parts can be fetched from, one for each vendor that the app supports.</summary>
public sealed class PartSources(IEnumerable<IPartSource> sources)
{
    /// <summary>Finds a vendor's catalog. Upper and lower case don't matter.</summary>
    public ErrorOr<IPartSource> Find(string? vendor)
    {
        var name = Vendor.Normalize(vendor ?? "");
        return sources.FirstOrDefault(s => s.Vendor == name) is { } source
            ? ErrorOrFactory.From(source)
            : ImportErrors.NoCatalog(vendor);
    }
}
