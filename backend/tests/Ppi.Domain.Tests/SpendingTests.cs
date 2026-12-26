namespace Ppi.Domain.Tests;

public sealed class SpendingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public void Expense_returns_every_broken_rule_and_changes_nothing()
    {
        var expense = Expense.Create(new(new(2025, 12, 30), " Tubing ", 30m, "pln"), Now).Value;

        var wrong = expense.Update(new(null, " ", null, "PLN"), Now);
        var future = expense.Update(new(new(2026, 1, 4), "Drill", 1m, null), Now);

        Assert.Equal(
            ["Spending.DateRequired", "Spending.NameRequired", "Spending.AmountRequired"],
            wrong.Errors.Select(e => e.Code)
        );
        Assert.Equal(
            ["Spending.DateOutOfRange", "PartVendor.CurrencyRequired"],
            future.Errors.Select(e => e.Code)
        );
        Assert.Equal(
            (new DateOnly(2025, 12, 30), "Tubing", 30m, "PLN"),
            (expense.Date, expense.Name, expense.Amount, expense.Currency)
        );
    }

    [Fact]
    public void Purchase_has_the_day_on_which_the_pieces_were_bought()
    {
        var part = Part.Create(new("Capacitor", 0), Now).Value;

        Assert.False(part.Buy(10, 1m, "PLN", Now).IsError);
        Assert.False(part.Buy(10, 1m, "PLN", Now, new(2025, 11, 5)).IsError);
        Assert.True(part.Buy(10, 1m, "PLN", Now, new(1999, 1, 1)).IsError);

        Assert.Equal(20, part.QuantityInStock);
        Assert.Equal(
            [new DateOnly(2026, 1, 2), new DateOnly(2025, 11, 5)],
            part.Purchases.Select(p => p.BoughtOn)
        );
        var first = part.Purchases.First();
        Assert.True(first.ChangeDate(null, Now).IsError);
        Assert.False(first.ChangeDate(new(2025, 12, 1), Now).IsError);
        Assert.Equal(new DateOnly(2025, 12, 1), first.BoughtOn);
    }

    [Fact]
    public void Invoice_item_that_was_partly_used_is_paid_in_full()
    {
        var part = Part.Create(new("Capacitor", 0), Now).Value;

        var bag = ReceivedBag.CreateFromInvoice(
            part,
            "INV",
            "1",
            "SKU",
            "ORDER",
            60,
            null,
            Now,
            0.5m,
            "PLN",
            new DateOnly(2025, 11, 5),
            100
        );

        Assert.Equal("INV/1", bag.Value.InvoiceLine);
        Assert.Equal(60, part.QuantityInStock);
        var purchase = Assert.Single(part.Purchases);
        Assert.Equal(
            (60, 100, new DateOnly(2025, 11, 5), "INV/1"),
            (purchase.Quantity, purchase.PaidQuantity, purchase.BoughtOn, purchase.InvoiceLine)
        );
    }
}
