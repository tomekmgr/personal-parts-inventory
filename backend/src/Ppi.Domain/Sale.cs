using ErrorOr;

namespace Ppi.Domain;

/// <summary>Finished boards of one project that were sold together. It stays when the project is deleted.</summary>
public sealed class Sale
{
    public const int NoteLength = 500;

    private readonly List<FinishedBoard> _boards = [];

    // For EF Core.
    private Sale() { }

    public Guid Id { get; private set; }

    /// <summary>Null after the project was deleted.</summary>
    public Guid? ProjectId { get; private set; }

    /// <summary>What the project was called when its boards were finished.</summary>
    public string ProjectName { get; private set; } = null!;
    public DateOnly SoldOn { get; private set; }

    /// <summary>What the buyer paid for one board.</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>The currency of the price and the fee.</summary>
    public string Currency { get; private set; } = null!;

    /// <summary>What the whole sale cost the seller, such as the fee of a marketplace. 0 if nothing.</summary>
    public decimal Fee { get; private set; }
    public string? Note { get; private set; }

    /// <summary>The boards that left the stock.</summary>
    public IReadOnlyCollection<FinishedBoard> Boards => _boards.AsReadOnly();

    /// <summary>What the buyer paid in total.</summary>
    public decimal Income => _boards.Count * UnitPrice;

    /// <summary>Sells the oldest boards, or returns every rule that the values break.</summary>
    /// <param name="inStock">All boards of one project that are in stock.</param>
    public static ErrorOr<Sale> Create(
        IReadOnlyCollection<FinishedBoard> inStock,
        int? quantity,
        SaleDetails details,
        DateTimeOffset now
    )
    {
        var sale = new Sale { Id = Guid.CreateVersion7() };
        List<Error> errors = [];
        if (quantity is null or < 1)
        {
            errors.Add(SaleErrors.QuantityRequired);
        }
        else if (quantity > inStock.Count)
        {
            errors.Add(SaleErrors.NotEnoughInStock(inStock.Count));
        }

        errors.AddRange(sale.Update(details, now).ErrorsOrEmptyList);
        if (errors.Count > 0)
        {
            return errors;
        }

        sale._boards.AddRange(
            inStock
                .OrderBy(b => b.FinishedOn)
                .ThenBy(b => b.AddedAt)
                .ThenBy(b => b.BoardNumber)
                .ThenBy(b => b.Id)
                .Take(quantity!.Value)
        );
        sale._boards.ForEach(b => b.Sell(sale));
        sale.ProjectId = sale._boards[^1].ProjectId;
        sale.ProjectName = sale._boards[^1].ProjectName;
        return sale;
    }

    /// <summary>Replaces the values, or changes nothing and returns every rule that they break.</summary>
    public ErrorOr<Updated> Update(SaleDetails details, DateTimeOffset now)
    {
        var note = Text.Clean(details.Note);
        var price = Price.Create(details.UnitPrice, details.Currency);

        List<Error> errors = [];
        // Tomorrow is allowed, because the user can be in a time zone that is ahead.
        if (
            details.SoldOn is null
            || details.SoldOn.Value.Year < 2000
            || details.SoldOn > DateOnly.FromDateTime(now.UtcDateTime).AddDays(1)
        )
        {
            errors.Add(SaleErrors.DateOutOfRange);
        }

        if (details.UnitPrice is null)
        {
            errors.Add(SaleErrors.PriceRequired);
        }

        errors.AddRange(price.ErrorsOrEmptyList);
        if (details.Fee is < 0 or > PartLimits.UnitPrice)
        {
            errors.Add(SaleErrors.FeeOutOfRange);
        }

        Text.CheckLength(errors, note, NoteLength, "Sale.Note", "note");
        if (errors.Count > 0)
        {
            return errors;
        }

        SoldOn = details.SoldOn!.Value;
        UnitPrice = price.Value!.Amount;
        Currency = price.Value.Currency;
        Fee = Price.Round(details.Fee ?? 0);
        Note = note;
        return Result.Updated;
    }
}

/// <summary>What a user enters about a sale. <see cref="Sale"/> checks it.</summary>
/// <param name="UnitPrice">What the buyer paid for one board.</param>
/// <param name="Fee">What the whole sale cost the seller. Null if nothing.</param>
/// <param name="Note">Such as who bought it.</param>
public sealed record SaleDetails(
    DateOnly? SoldOn,
    decimal? UnitPrice,
    string? Currency,
    decimal? Fee,
    string? Note
);
