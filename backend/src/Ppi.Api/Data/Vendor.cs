namespace Ppi.Api.Data;

/// <summary>A shop or distributor. Shared by every part that it sells.</summary>
public class Vendor
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Upper-case name, so "Mouser" and "mouser" are the same vendor.</summary>
    public required string NormalizedName { get; set; }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();
}
