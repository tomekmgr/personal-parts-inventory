using ErrorOr;

namespace Ppi.Domain;

/// <summary>A shop or distributor. Shared by every part that it sells.</summary>
public sealed class Vendor
{
    // For EF Core.
    private Vendor() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>Upper-case name, so "Mouser" and "mouser" are the same vendor.</summary>
    public string NormalizedName { get; private set; } = null!;

    /// <summary>Creates a vendor, or returns every rule that the values break.</summary>
    public static ErrorOr<Vendor> Create(string? name)
    {
        if (Text.Clean(name) is not { } cleanName)
        {
            return VendorErrors.NameRequired;
        }

        List<Error> errors = [];
        Text.CheckLength(errors, cleanName, PartLimits.ShortText, "Vendor.Name", "vendor's name");
        return errors.Count > 0
            ? errors
            : new Vendor
            {
                Id = Guid.CreateVersion7(),
                Name = cleanName,
                NormalizedName = Normalize(cleanName),
            };
    }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();
}
