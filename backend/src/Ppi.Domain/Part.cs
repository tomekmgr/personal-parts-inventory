using ErrorOr;

namespace Ppi.Domain;

/// <summary>An electronic component kept in the inventory.</summary>
public sealed class Part
{
    private readonly List<PartVendor> _vendors = [];
    private readonly List<Purchase> _purchases = [];

    // For EF Core.
    private Part() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? ManufacturerPartNumber { get; private set; }
    public string? Manufacturer { get; private set; }
    public string? Category { get; private set; }
    public string? Package { get; private set; }
    public string? Location { get; private set; }
    public string? Notes { get; private set; }
    public int QuantityInStock { get; private set; }

    /// <summary>
    /// Whether more pieces were used than the stock said, so the user should count them.
    /// Counting it or saving its details clears it.
    /// </summary>
    public bool NeedsCount { get; private set; }

    /// <summary>
    /// What one piece in stock cost on average, as far as the user said. It stays when the stock runs out.
    /// Null if the user never entered a price.
    /// </summary>
    public decimal? AverageCost { get; private set; }
    public string? CostCurrency { get; private set; }

    /// <summary>Whether the average also counts pieces whose price the user didn't enter.</summary>
    public bool CostIsEstimated { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<PartVendor> Vendors => _vendors.AsReadOnly();
    public IReadOnlyCollection<Purchase> Purchases => _purchases.AsReadOnly();

    /// <summary>
    /// The average cost, or else an estimate from the first vendor that has a price. Null if there is neither.
    /// Needs the vendors to be loaded.
    /// </summary>
    public Cost? Cost =>
        AverageCost is { } average ? new(average, CostCurrency!, CostIsEstimated) : VendorPrice;

    /// <summary>
    /// What one more piece will probably cost: the price of the first vendor that has one, or else what the
    /// user paid before. Null if there is neither. Needs the vendors to be loaded.
    /// </summary>
    public Cost? ReorderCost =>
        VendorPrice ?? (Cost is { } paid ? paid with { IsEstimated = true } : null);

    private Cost? VendorPrice =>
        _vendors.Where(v => v.UnitPrice is not null).MinBy(v => v.Position) is { } vendor
            ? new(vendor.UnitPrice!.Value, vendor.Currency!, true)
            : null;

    public Guid? SubstituteGroupId { get; private set; }
    public SubstituteGroup? SubstituteGroup { get; private set; }

    /// <summary>The other parts that the user says can replace this one.</summary>
    public IEnumerable<Part> Substitutes => SubstituteGroup?.Parts.Where(p => p.Id != Id) ?? [];

    /// <summary>The same for all parts that can replace each other. They share their stock.</summary>
    public Guid PoolId => SubstituteGroupId ?? Id;

    /// <summary>How many pieces there are, together with the parts that can replace this one.</summary>
    public long PooledStock => QuantityInStock + Substitutes.Sum(p => (long)p.QuantityInStock);

    /// <summary>Creates a part, or returns every rule that the details break.</summary>
    public static ErrorOr<Part> Create(PartDetails details, DateTimeOffset now)
    {
        var part = new Part { Id = Guid.CreateVersion7(), CreatedAt = now };
        var updated = part.Update(details, now);
        return updated.IsError ? updated.Errors : part;
    }

    /// <summary>Replaces the details, or changes nothing and returns every rule that they break.</summary>
    public ErrorOr<Updated> Update(PartDetails details, DateTimeOffset now)
    {
        var name = Text.Clean(details.Name);
        var manufacturerPartNumber = Text.Clean(details.ManufacturerPartNumber);
        var manufacturer = Text.Clean(details.Manufacturer);
        var category = Text.Clean(details.Category);
        var package = Text.Clean(details.Package);
        var location = Text.Clean(details.Location);
        var notes = Text.Clean(details.Notes);

        List<Error> errors = [];
        if (name is null)
        {
            errors.Add(PartErrors.NameRequired);
        }

        if (details.QuantityInStock is null)
        {
            errors.Add(PartErrors.QuantityRequired);
        }
        else if (details.QuantityInStock < 0)
        {
            errors.Add(PartErrors.QuantityNegative);
        }

        Text.CheckLength(errors, name, PartLimits.Name, "Part.Name", "name");
        Text.CheckLength(
            errors,
            manufacturerPartNumber,
            PartLimits.ShortText,
            "Part.ManufacturerPartNumber",
            "manufacturer part number"
        );
        Text.CheckLength(
            errors,
            manufacturer,
            PartLimits.ShortText,
            "Part.Manufacturer",
            "manufacturer"
        );
        Text.CheckLength(errors, category, PartLimits.ShortText, "Part.Category", "category");
        Text.CheckLength(errors, package, PartLimits.ShortText, "Part.Package", "package");
        Text.CheckLength(errors, location, PartLimits.ShortText, "Part.Location", "location");
        Text.CheckLength(errors, notes, PartLimits.Notes, "Part.Notes", "notes");
        var cost = Price.Create(details.AverageCost, details.CostCurrency);
        errors.AddRange(cost.ErrorsOrEmptyList);

        if (errors.Count > 0)
        {
            return errors;
        }

        Name = name!;
        ManufacturerPartNumber = manufacturerPartNumber;
        Manufacturer = manufacturer;
        Category = category;
        Package = package;
        Location = location;
        Notes = notes;
        QuantityInStock = details.QuantityInStock!.Value;
        EnterCost(cost.Value);
        NeedsCount = false;
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>
    /// Takes pieces out of stock, and returns how many there were. If the user has more in hand than
    /// the stock says, the stock stops at 0 and the part has to be counted.
    /// </summary>
    internal int Take(int quantity, DateTimeOffset now)
    {
        var taken = Math.Min(quantity, QuantityInStock);
        QuantityInStock -= taken;
        NeedsCount |= taken < quantity;
        UpdatedAt = now;
        return taken;
    }

    /// <summary>Puts pieces back in stock.</summary>
    /// <param name="cost">What they cost when they were taken, if known.</param>
    internal void PutBack(int quantity, Cost? cost, DateTimeOffset now)
    {
        // Without an average, the estimate still holds. Another currency can't be averaged.
        if (AverageCost is not null && cost is not null && cost.Currency == CostCurrency)
        {
            BlendCost(quantity, cost);
        }

        QuantityInStock = (int)Math.Min((long)QuantityInStock + quantity, int.MaxValue);
        UpdatedAt = now;
    }

    /// <summary>Adds pieces to the stock, or removes them if the change is negative.</summary>
    public ErrorOr<Updated> AdjustStock(int? change, DateTimeOffset now)
    {
        if (change is null)
        {
            return PartErrors.QuantityRequired;
        }

        var quantity = (long)QuantityInStock + change.Value;
        if (quantity < 0)
        {
            return PartErrors.QuantityNegative;
        }

        QuantityInStock = (int)Math.Min(quantity, int.MaxValue);
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>Sets the stock to the number of pieces that the user counted.</summary>
    public ErrorOr<Updated> Count(int? quantity, DateTimeOffset now)
    {
        if (quantity is null)
        {
            return PartErrors.QuantityRequired;
        }

        if (quantity < 0)
        {
            return PartErrors.QuantityNegative;
        }

        QuantityInStock = quantity.Value;
        NeedsCount = false;
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>Adds pieces that the user bought, and averages their price with the cost of the others.</summary>
    /// <param name="boughtOn">The day on which the money was spent. Null for today.</param>
    public ErrorOr<Updated> Buy(
        int? quantity,
        decimal? unitPrice,
        string? currency,
        DateTimeOffset now,
        DateOnly? boughtOn = null
    )
    {
        var price = CheckPrice(unitPrice, currency);
        List<Error> errors = [.. price.ErrorsOrEmptyList];
        CheckBoughtOn(errors, boughtOn, now);
        if (unitPrice is null)
        {
            errors.Add(PartErrors.PriceRequired);
        }

        CheckAdded(errors, quantity);
        if (errors.Count > 0)
        {
            return errors;
        }

        AddPieces(quantity!.Value, price.Value, new(boughtOn), now);
        return Result.Updated;
    }

    /// <summary>
    /// Adds the pieces of a bag, and records where the part is kept now.
    /// Without a price, their cost is an estimate.
    /// </summary>
    internal ErrorOr<Updated> Receive(
        int? quantity,
        string? location,
        decimal? unitPrice,
        string? currency,
        DateTimeOffset now,
        PurchaseOrigin? origin = null
    )
    {
        var cleanLocation = Text.Clean(location);
        var price = CheckPrice(unitPrice, currency);

        List<Error> errors = [.. price.ErrorsOrEmptyList];
        CheckAdded(errors, quantity);
        CheckBoughtOn(errors, origin?.BoughtOn, now);
        Text.CheckLength(errors, cleanLocation, PartLimits.ShortText, "Part.Location", "location");
        if (errors.Count > 0)
        {
            return errors;
        }

        AddPieces(quantity!.Value, price.Value, origin, now);
        Location = cleanLocation;
        return Result.Updated;
    }

    private static void CheckBoughtOn(List<Error> errors, DateOnly? boughtOn, DateTimeOffset now)
    {
        if (boughtOn is not null)
        {
            SpendingDate.Check(errors, boughtOn, now);
        }
    }

    private void CheckAdded(List<Error> errors, int? quantity)
    {
        if (quantity is null or < 1)
        {
            errors.Add(ReceivedBagErrors.QuantityRequired);
        }
        else if ((long)QuantityInStock + quantity.Value > int.MaxValue)
        {
            errors.Add(ReceivedBagErrors.TooMany);
        }
    }

    private ErrorOr<Price?> CheckPrice(decimal? unitPrice, string? currency)
    {
        var price = Price.Create(unitPrice, currency);
        return
            !price.IsError
            && price.Value is { } entered
            && QuantityInStock > 0
            && AverageCost is not null
            && CostCurrency != entered.Currency
            ? PartErrors.CostCurrencyDiffers(CostCurrency!)
            : price;
    }

    private void AddPieces(int quantity, Price? price, PurchaseOrigin? origin, DateTimeOffset now)
    {
        if (price is not null)
        {
            _purchases.Add(Purchase.Create(this, quantity, price, origin, now));
            BlendCost(quantity, new(price.Amount, price.Currency, false));
        }
        else if (AverageCost is not null)
        {
            CostIsEstimated = true;
        }

        QuantityInStock += quantity;
        UpdatedAt = now;
    }

    /// <summary>
    /// Averages the cost of pieces that are about to be added with the cost of those in stock.
    /// If nothing comparable is known about those in stock, they are taken to have cost the same.
    /// </summary>
    private void BlendCost(int quantity, Cost added)
    {
        if (quantity == 0)
        {
            return;
        }

        if (QuantityInStock == 0)
        {
            SetCost(added);
        }
        else if (Cost is not { } current || current.Currency != added.Currency)
        {
            SetCost(added with { IsEstimated = true });
        }
        else
        {
            var total = current.Amount * QuantityInStock + added.Amount * quantity;
            SetCost(
                new(
                    Price.Round(total / ((decimal)QuantityInStock + quantity)),
                    added.Currency,
                    current.IsEstimated || added.IsEstimated
                )
            );
        }
    }

    /// <summary>Corrects what one piece in stock cost, or clears it if there is no amount.</summary>
    public ErrorOr<Updated> CorrectCost(decimal? amount, string? currency, DateTimeOffset now)
    {
        var cost = Price.Create(amount, currency);
        if (cost.IsError)
        {
            return cost.Errors;
        }

        EnterCost(cost.Value);
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>Saves the average that the user entered. If it is the same as before, it stays an estimate.</summary>
    private void EnterCost(Price? entered)
    {
        if (entered is null)
        {
            SetCost(null);
        }
        else if (AverageCost != entered.Amount || CostCurrency != entered.Currency)
        {
            SetCost(new(entered.Amount, entered.Currency, false));
        }
    }

    private void SetCost(Cost? cost)
    {
        AverageCost = cost?.Amount;
        CostCurrency = cost?.Currency;
        CostIsEstimated = cost?.IsEstimated ?? false;
    }

    /// <summary>
    /// Upper-case part number, so "ne555p" and "NE555P" are the same part. Null if there is none.
    /// </summary>
    public static string? NormalizeNumber(string? manufacturerPartNumber) =>
        Text.Clean(manufacturerPartNumber)?.ToUpperInvariant();

    /// <summary>
    /// Records that two parts can replace each other. What could already replace either of them can then
    /// replace both. Returns the group that this leaves without parts, if any, so that it can be deleted.
    /// </summary>
    public ErrorOr<SubstituteGroup?> AddSubstitute(Part other)
    {
        if (other.Id == Id)
        {
            return PartErrors.SubstituteForItself;
        }

        if (SubstituteGroupId is not null && SubstituteGroupId == other.SubstituteGroupId)
        {
            return (SubstituteGroup?)null;
        }

        var group = SubstituteGroup ?? other.SubstituteGroup ?? SubstituteGroup.Create();
        var emptied = other.SubstituteGroup == group ? null : other.SubstituteGroup;
        foreach (var part in new[] { this, other }.Concat(emptied?.Parts ?? []).Distinct().ToList())
        {
            part.MoveTo(group);
        }

        return emptied;
    }

    /// <summary>
    /// Records that this part can't replace the others any more. Returns the group that this leaves
    /// without parts, if any, so that it can be deleted.
    /// </summary>
    public SubstituteGroup? RemoveFromSubstitutes()
    {
        var group = SubstituteGroup;
        MoveTo(null);
        if (group?.Parts.Count == 1)
        {
            group.Parts.Single().MoveTo(null);
        }

        return group?.Parts.Count == 0 ? group : null;
    }

    private void MoveTo(SubstituteGroup? group)
    {
        if (SubstituteGroup == group)
        {
            return;
        }

        SubstituteGroup?.Remove(this);
        group?.Add(this);
        SubstituteGroup = group;
        SubstituteGroupId = group?.Id;
    }

    public void ClearVendors() => _vendors.Clear();

    /// <summary>
    /// Records that a vendor sells this part. The same vendor can be added again with a different SKU,
    /// such as cut tape and full reel.
    /// </summary>
    public ErrorOr<PartVendor> AddVendor(
        Vendor vendor,
        string? sku = null,
        string? url = null,
        decimal? unitPrice = null,
        string? currency = null
    )
    {
        var position = _vendors.Count == 0 ? 0 : _vendors.Max(v => v.Position) + 1;
        var created = PartVendor.Create(Id, vendor, sku, url, unitPrice, currency, position);
        if (created.IsError)
        {
            return created;
        }

        if (_vendors.Any(v => v.VendorId == vendor.Id && v.Sku == created.Value.Sku))
        {
            return PartErrors.VendorRepeated(vendor.Name);
        }

        _vendors.Add(created.Value);
        return created;
    }

    /// <summary>Replaces what one of the part's vendors asks for one piece.</summary>
    public ErrorOr<Updated> ChangeVendorPrice(
        Guid partVendorId,
        decimal unitPrice,
        string currency,
        DateTimeOffset now
    )
    {
        var price = Price.Create(unitPrice, currency);
        if (price.IsError)
        {
            return price.Errors;
        }

        _vendors.Single(v => v.Id == partVendorId).ChangePrice(price.Value!);
        UpdatedAt = now;
        return Result.Updated;
    }
}
