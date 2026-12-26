using Ppi.Application.Scan;

namespace Ppi.Application.Tests;

public sealed class BagLabelTests
{
    [Fact]
    public void Reads_every_field()
    {
        var label = BagLabel
            .Read(
                "QTY:100 PN:0603B104K101CT PO:12345678/3 MFR:WALSIN MPN:0603B104K101CT CoO:CN RoHS https://www.tme.eu/details/0603B104K101CT"
            )
            .Value;

        Assert.Equal(
            new BagLabel(
                "TME",
                "0603B104K101CT",
                "0603B104K101CT",
                "WALSIN",
                "12345678/3",
                100,
                "https://www.tme.eu/details/0603B104K101CT"
            ),
            label
        );
    }

    [Theory]
    [InlineData("QTY:5 PN:LM358D PO:1/2 MFR:TEXAS INSTRUMENTS MPN:LM358D/NOPB RoHS https://x.eu/a")]
    [InlineData("QTY:5 PN:LM358D PO:1/2 MFR:TEXAS INSTRUMENTS MPN:LM358D/NOPB https://x.eu/a")]
    [InlineData("QTY:5\nPN:LM358D\r\nPO:1/2 CPO:my order MFR:TEXAS INSTRUMENTS\nMPN:LM358D/NOPB")]
    public void Reads_values_with_spaces_and_labels_with_other_fields(string text)
    {
        var label = BagLabel.Read(text).Value;

        Assert.Equal("LM358D", label.Sku);
        Assert.Equal("LM358D/NOPB", label.ManufacturerPartNumber);
        Assert.Equal("TEXAS INSTRUMENTS", label.Manufacturer);
        Assert.Equal("1/2", label.OrderNumber);
        Assert.Equal(5, label.Quantity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://www.tme.eu/details/0603B104K101CT")]
    [InlineData("WIFI:S:home;T:WPA;P:secret;;")]
    [InlineData("PN: MPN:")]
    public void Rejects_other_codes(string? text) => Assert.True(BagLabel.Read(text).IsError);

    [Fact]
    public void Leaves_out_what_the_label_does_not_say()
    {
        var label = BagLabel.Read("PN:ABC QTY:many").Value;

        Assert.Equal(new BagLabel("TME", "ABC", "ABC", null, null, null, null), label);
    }
}
