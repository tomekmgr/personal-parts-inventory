namespace Ppi.Domain.Tests;

public sealed class PartCostTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static Part CreatePart(int stock, decimal? listed = null)
    {
        var part = Part.Create(new("Capacitor", stock), Now).Value;
        var vendor = Vendor.Create("TME").Value;
        part.AddVendor(vendor, "A");
        part.AddVendor(vendor, "B", unitPrice: listed, currency: "EUR");
        return part;
    }

    [Fact]
    public void Buy_averages_the_price_with_the_stock()
    {
        var part = CreatePart(0);

        part.Buy(100, 0.02m, "eur", Now);
        part.Buy(200, 0.01m, "EUR", Now);

        Assert.Equal(300, part.QuantityInStock);
        Assert.Equal(new Cost(0.013333m, "EUR", false), part.Cost);
        Assert.Equal([100, 200], part.Purchases.Select(p => p.Quantity));
    }

    [Fact]
    public void Stock_without_a_price_is_estimated()
    {
        Assert.Null(CreatePart(10).Cost);

        var listed = CreatePart(10, listed: 0.5m);
        Assert.Equal(new Cost(0.5m, "EUR", true), listed.Cost);
        listed.Buy(10, 0.1m, "EUR", Now);
        Assert.Equal(new Cost(0.3m, "EUR", true), listed.Cost);

        // Nothing to compare with, so the old pieces count at the new price.
        foreach (var part in new[] { CreatePart(10), CreatePart(10, listed: 0.5m) })
        {
            part.Buy(10, 2m, "PLN", Now);
            Assert.Equal(new Cost(2m, "PLN", true), part.Cost);
        }
    }

    [Fact]
    public void The_average_starts_again_when_the_stock_ran_out()
    {
        var part = CreatePart(10, listed: 0.5m);
        part.Buy(10, 0.1m, "EUR", Now);
        part.AdjustStock(-20, Now);
        Assert.Equal(0.3m, part.Cost!.Amount);

        part.Buy(5, 4m, "PLN", Now);

        Assert.Equal(new Cost(4m, "PLN", false), part.Cost);
    }

    [Fact]
    public void Buy_returns_every_broken_rule_and_changes_nothing()
    {
        var part = CreatePart(0);
        part.Buy(10, 1m, "EUR", Now);

        Assert.Equal(
            [PartErrors.PriceRequired, ReceivedBagErrors.QuantityRequired],
            part.Buy(0, null, null, Now).Errors
        );
        Assert.Equal(
            PartErrors.CostCurrencyDiffers("EUR"),
            part.Buy(10, 1m, "PLN", Now).FirstError
        );
        Assert.Equal(PartVendorErrors.CurrencyRequired, part.Buy(1, 1m, " ", Now).FirstError);

        Assert.Equal(10, part.QuantityInStock);
        Assert.Single(part.Purchases);

        // Errors of one call don't leak into the next.
        Assert.False(part.Buy(1, 1m, "EUR", Now).IsError);
    }

    [Fact]
    public void Saving_the_part_keeps_an_estimate_until_the_user_changes_it()
    {
        var part = CreatePart(10, listed: 0.5m);
        part.Buy(10, 0.1m, "EUR", Now);

        part.Update(new("Capacitor", 25, AverageCost: 0.3m, CostCurrency: "EUR"), Now);
        Assert.Equal(new Cost(0.3m, "EUR", true), part.Cost);

        part.Update(new("Capacitor", 25, AverageCost: 0.2m, CostCurrency: "EUR"), Now);
        Assert.Equal(new Cost(0.2m, "EUR", false), part.Cost);

        part.Update(new("Capacitor", 25), Now);
        Assert.Equal(new Cost(0.5m, "EUR", true), part.Cost);
        Assert.True(part.Update(new("Capacitor", 25, AverageCost: 1m), Now).IsError);
    }

    [Fact]
    public void Placed_pieces_keep_their_cost_and_bring_it_back()
    {
        var part = CreatePart(0);
        part.Buy(4, 1m, "EUR", Now);
        var project = Project.Create("Weather station", null, Now).Value;
        var run = AssemblyRun
            .Start(project, 1, [new("Top side", PhaseKind.Top)], [new(0, 4, part, "C1")], Now)
            .Value;
        var step = run.Steps.Single();

        run.Place(step.Id, 1, Now);
        part.Buy(12, 2m, "EUR", Now);
        Assert.Equal(new Cost(1m, "EUR", false), step.Placements.Single().Cost);
        Assert.Equal(2m, part.Cost!.Amount);

        run.Unplace(step.Id, 1, Now);
        Assert.Equal((16, 1.75m), (part.QuantityInStock, part.Cost!.Amount));
    }
}
