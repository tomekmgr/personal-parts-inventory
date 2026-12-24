using ErrorOr;

namespace Ppi.Domain;

public static class VendorErrors
{
    public static Error NameRequired { get; } =
        Error.Validation("Vendor.NameRequired", "Enter the vendor's name.");
}
