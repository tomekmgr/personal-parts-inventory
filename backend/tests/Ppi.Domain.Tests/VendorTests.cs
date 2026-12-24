namespace Ppi.Domain.Tests;

public sealed class VendorTests
{
    [Fact]
    public void Create_trims_the_name_and_normalizes_its_letter_case()
    {
        var vendor = Vendor.Create(" Mouser ").Value;

        Assert.Equal("Mouser", vendor.Name);
        Assert.Equal(Vendor.Normalize("mouser"), vendor.NormalizedName);
    }

    [Fact]
    public void Create_refuses_a_missing_or_too_long_name()
    {
        Assert.Equal("Vendor.NameRequired", Vendor.Create(" ").FirstError.Code);
        Assert.Equal(
            "Vendor.NameTooLong",
            Vendor.Create(new string('x', PartLimits.ShortText + 1)).FirstError.Code
        );
    }
}
