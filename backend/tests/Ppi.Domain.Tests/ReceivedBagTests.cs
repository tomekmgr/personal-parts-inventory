namespace Ppi.Domain.Tests;

public sealed class ReceivedBagTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static Part CreatePart(int stock) =>
        Part.Create(new("Capacitor", stock, Location: "Drawer 3"), Now).Value;

    [Fact]
    public void Create_adds_the_pieces_and_moves_the_part()
    {
        var part = CreatePart(20);

        var bag = ReceivedBag.Create(part, " ABC ", "1/3", 100, "Drawer 4", Now.AddDays(1)).Value;

        Assert.Equal(120, part.QuantityInStock);
        Assert.Equal("Drawer 4", part.Location);
        Assert.Equal(Now.AddDays(1), part.UpdatedAt);
        Assert.Equal(
            (part.Id, "ABC", "1/3", 100),
            (bag.PartId, bag.Sku, bag.OrderNumber, bag.Quantity)
        );
    }

    [Fact]
    public void CreateFromInvoice_records_the_item_and_keeps_the_location()
    {
        var part = CreatePart(20);

        var received = ReceivedBag
            .CreateFromInvoice(part, " 77 ", "3", "ABC", "1", 100, " ", Now, 0.5m, "PLN")
            .Value;

        Assert.Equal((120, "Drawer 3"), (part.QuantityInStock, part.Location));
        Assert.Equal(
            ("77/3", "1", 100),
            (received.InvoiceLine, received.OrderNumber, received.Quantity)
        );
        Assert.Equal(0.5m, Assert.Single(part.Purchases).UnitPrice);
    }

    [Fact]
    public void CreateFromInvoice_changes_nothing_without_an_invoice_number()
    {
        var part = CreatePart(20);

        var received = ReceivedBag.CreateFromInvoice(part, null, "3", "ABC", "1", 100, null, Now);

        Assert.Equal(ReceivedBagErrors.InvoiceRequired, received.FirstError);
        Assert.Equal(20, part.QuantityInStock);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(int.MaxValue)]
    public void Create_changes_nothing_when_the_quantity_is_wrong(int? quantity)
    {
        var part = CreatePart(20);

        Assert.True(ReceivedBag.Create(part, "ABC", null, quantity, "Drawer 4", Now).IsError);

        Assert.Equal(20, part.QuantityInStock);
        Assert.Equal("Drawer 3", part.Location);
    }
}
