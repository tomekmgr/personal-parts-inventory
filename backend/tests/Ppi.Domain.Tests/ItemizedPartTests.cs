namespace Ppi.Domain.Tests;

public sealed class ItemizedPartTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static Part CreateStrips(int strips) =>
        Part.Create(new("Pin strip", strips, AverageCost: 2m, CostCurrency: "EUR"), Now).Value;

    private static Part CreateItemized(int strips)
    {
        var part = CreateStrips(strips);
        Assert.False(part.Itemize(40, " pins ", Now).IsError);
        return part;
    }

    private static AssemblyRun Start(Part part, int boards, int? unitsEach)
    {
        var project = Project.Create("Altimeter", null, Now).Value;
        return AssemblyRun
            .Start(
                project,
                boards,
                [new("Bottom side", PhaseKind.Bottom)],
                [new(0, 1, part, "J1", UnitsEach: unitsEach)],
                Now
            )
            .Value;
    }

    [Theory]
    // Two whole strips give 6 pieces of 6 pins each.
    [InlineData(80, 6, 12, 0, 4)]
    [InlineData(80, 6, 13, 1, 34)]
    // The 10 pins left of a strip give one more piece. Then the last 4 are too short.
    [InlineData(50, 6, 1, 0, 44)]
    [InlineData(50, 6, 2, 0, 34)]
    [InlineData(4, 6, 1, 1, 34)]
    [InlineData(40, 40, 2, 1, 0)]
    // The longer rest is kept.
    [InlineData(70, 35, 1, 0, 30)]
    public void Cuts_pieces_from_one_strip_at_a_time(
        int stock,
        int each,
        int count,
        int missing,
        int left
    )
    {
        var after = CutStock.Of(40, stock).Take([new(each, count)]);

        Assert.Equal(missing, after.Missing);
        Assert.Equal(left, (after with { Packs = after.Packs + missing }).Units);
    }

    [Fact]
    public void Cuts_as_often_as_the_pieces_fit()
    {
        // 6 and 4 pins fit 4 times into a strip without a rest, and 6 alone only 6 times.
        Assert.Equal(8, CutStock.Of(40, 80).TimesFor([new(6, 1), new(4, 1)]));
        Assert.Equal(12, CutStock.Of(40, 80).TimesFor([new(6, 1)]));
        Assert.Equal(0, CutStock.Of(40, 5).TimesFor([new(6, 1)]));
        Assert.Equal(3, CutStock.Of(40, 40).TimesFor([new(6, 1), new(5, 1)]));
        // Without itemizing it is a plain division.
        Assert.Equal(3, CutStock.Of(1, 10).TimesFor([new(1, 3)]));
    }

    [Fact]
    public void Itemizing_converts_the_stock_and_its_cost()
    {
        var part = CreateItemized(2);

        Assert.Equal((80, 40, "pins"), (part.QuantityInStock, part.PackSize, part.Unit));
        Assert.Equal(0.05m, part.AverageCost);

        // 80 pins were 2 strips, whatever the number of pins was supposed to be.
        part.Itemize(36, "pins", Now);
        Assert.Equal(72, part.QuantityInStock);

        part.StopItemizing(Now);
        Assert.Equal((2, 1, null), (part.QuantityInStock, part.PackSize, part.Unit));
        Assert.Equal(2m, Math.Round(part.AverageCost!.Value, 4));
    }

    [Fact]
    public void Itemizing_returns_every_broken_rule_and_changes_nothing()
    {
        var part = CreateStrips(2);

        var result = part.Itemize(1, " ", Now);

        Assert.Equal([PartErrors.PackSizeOutOfRange, PartErrors.UnitRequired], result.Errors);
        Assert.Equal((2, 1), (part.QuantityInStock, part.PackSize));
    }

    [Fact]
    public void Buying_counts_strips_and_the_stock_counts_pins()
    {
        var part = CreateItemized(1);

        part.Buy(1, 4m, "EUR", Now);

        Assert.Equal(80, part.QuantityInStock);
        Assert.Equal(0.075m, part.AverageCost);
        var purchase = Assert.Single(part.Purchases);
        Assert.Equal((1, 4m), (purchase.Quantity, purchase.UnitPrice));
    }

    [Fact]
    public void Only_parts_that_are_itemized_alike_can_replace_each_other()
    {
        var part = CreateItemized(1);

        Assert.Equal(
            PartErrors.SubstituteUnitDiffers,
            part.AddSubstitute(CreateStrips(1)).FirstError
        );
        Assert.False(part.AddSubstitute(CreateItemized(1)).IsError);
        Assert.Equal(PartErrors.ItemizedWithSubstitutes, part.StopItemizing(Now).FirstError);
    }

    [Fact]
    public void Placing_throws_away_a_rest_that_is_too_short_and_undoing_brings_it_back()
    {
        var part = CreateItemized(2);
        var run = Start(part, boards: 7, unitsEach: 6);
        var step = run.Steps.Single();

        for (var board = 1; board <= 6; board++)
        {
            run.Place(step.Id, board, Now);
        }

        Assert.Equal(44, part.QuantityInStock);
        // A sixth of a strip, because the last 4 pins are waste.
        Assert.Equal(0.333333m, step.Placements.First().UnitCost);

        run.Place(step.Id, 7, Now);
        Assert.Equal(34, part.QuantityInStock);
        Assert.False(part.NeedsCount);

        run.Unplace(step.Id, 7, Now);
        Assert.Equal(44, part.QuantityInStock);
        Assert.Equal(0.05m, part.AverageCost);
    }

    [Fact]
    public void Placing_without_a_long_enough_piece_asks_for_a_count()
    {
        var part = CreateItemized(1);
        part.Count(4, Now);
        var run = Start(part, boards: 1, unitsEach: 6);

        run.Place(run.Steps.Single().Id, 1, Now);

        Assert.Equal(0, part.QuantityInStock);
        Assert.True(part.NeedsCount);
    }

    [Fact]
    public void A_run_that_used_whole_strips_can_still_be_undone()
    {
        var part = CreateStrips(2);
        var run = Start(part, boards: 2, unitsEach: null);
        var step = run.Steps.Single();
        run.Place(step.Id, 1, Now);

        part.Itemize(40, "pins", Now);
        run.Itemize(part, 6);
        run.Place(step.Id, 2, Now);
        Assert.Equal(34, part.QuantityInStock);

        run.Unplace(step.Id, 1, Now);
        Assert.Equal(74, part.QuantityInStock);
        Assert.Equal(0.05m, part.AverageCost);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(41)]
    public void A_line_must_say_how_much_each_piece_takes(int? unitsEach)
    {
        var project = Project.Create("Altimeter", null, Now).Value;

        var line = project.AddLine(new(1, UnitsEach: unitsEach), CreateItemized(1));

        Assert.Equal(PartErrors.UnitsEachOutOfRange(40, "pins"), line.FirstError);
    }
}
