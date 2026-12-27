namespace Ppi.Domain.Tests;

public sealed class PartTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static Part CreatePart() => Part.Create(new("NE555 timer", 12), Now).Value;

    [Fact]
    public void Create_trims_text_and_drops_blank_text()
    {
        var part = Part.Create(
            new("  NE555 timer ", 12, Package: " DIP-8 ", Notes: "  "),
            Now
        ).Value;

        Assert.Equal("NE555 timer", part.Name);
        Assert.Equal("DIP-8", part.Package);
        Assert.Null(part.Notes);
        Assert.Equal(12, part.QuantityInStock);
        Assert.Equal(Now, part.CreatedAt);
        Assert.Equal(Now, part.UpdatedAt);
        Assert.NotEqual(Guid.Empty, part.Id);
    }

    [Fact]
    public void Create_returns_every_broken_rule()
    {
        var result = Part.Create(
            new(" ", -1, Category: new string('x', PartLimits.ShortText + 1)),
            Now
        );

        Assert.True(result.IsError);
        Assert.Equal(
            ["Part.NameRequired", "Part.QuantityNegative", "Part.CategoryTooLong"],
            result.Errors.Select(e => e.Code)
        );
    }

    [Fact]
    public void Create_accepts_text_at_the_limit()
    {
        Assert.False(Part.Create(new(new string('x', PartLimits.Name), 0), Now).IsError);
        Assert.True(Part.Create(new(new string('x', PartLimits.Name + 1), 0), Now).IsError);
    }

    [Fact]
    public void Count_sets_the_stock()
    {
        var part = CreatePart();
        var later = Now.AddDays(1);

        Assert.False(part.Count(0, later).IsError);
        Assert.Equal((0, later), (part.QuantityInStock, part.UpdatedAt));
        Assert.Equal("Part.QuantityNegative", part.Count(-1, later).FirstError.Code);
        Assert.Equal("Part.QuantityRequired", part.Count(null, later).FirstError.Code);
        Assert.Equal(0, part.QuantityInStock);
    }

    [Fact]
    public void Update_replaces_every_detail()
    {
        var part = Part.Create(new("NE555 timer", 12, Location: "Drawer 3"), Now).Value;
        var later = Now.AddDays(1);

        var result = part.Update(new("NE555P", 7), later);

        Assert.False(result.IsError);
        Assert.Equal("NE555P", part.Name);
        Assert.Equal(7, part.QuantityInStock);
        Assert.Null(part.Location);
        Assert.Equal(Now, part.CreatedAt);
        Assert.Equal(later, part.UpdatedAt);
    }

    [Fact]
    public void Update_changes_nothing_when_a_rule_is_broken()
    {
        var part = CreatePart();

        var result = part.Update(new("NE555P", null), Now.AddDays(1));

        Assert.Equal("Part.QuantityRequired", Assert.Single(result.Errors).Code);
        Assert.Equal("NE555 timer", part.Name);
        Assert.Equal(Now, part.UpdatedAt);
    }

    [Fact]
    public void AddVendor_keeps_several_vendors_in_order()
    {
        var part = CreatePart();
        var tme = Vendor.Create("TME").Value;

        var first = part.AddVendor(tme, sku: "NE555P", unitPrice: 0.39m, currency: "eur");
        part.AddVendor(Vendor.Create("Mouser").Value);
        part.AddVendor(tme, sku: "NE555P-REEL");

        Assert.Equal("EUR", first.Value.Currency);
        Assert.Equal(
            ["TME", "Mouser", "TME"],
            part.Vendors.OrderBy(v => v.Position).Select(v => v.Vendor.Name)
        );
        Assert.All(part.Vendors, v => Assert.Equal(part.Id, v.PartId));
    }

    [Fact]
    public void AddVendor_refuses_the_same_vendor_and_sku_twice()
    {
        var part = CreatePart();
        var tme = Vendor.Create("TME").Value;
        part.AddVendor(tme, sku: "NE555P");

        var result = part.AddVendor(tme, sku: " NE555P ");

        Assert.Equal("Part.VendorRepeated", result.FirstError.Code);
        Assert.Single(part.Vendors);
    }

    [Theory]
    [InlineData("javascript:alert(1)", null, null, "PartVendor.UrlNotWeb")]
    [InlineData("www.tme.eu", null, null, "PartVendor.UrlNotWeb")]
    [InlineData(null, 1, null, "PartVendor.CurrencyRequired")]
    [InlineData(null, 1, "EURO", "PartVendor.CurrencyInvalid")]
    [InlineData(null, 1, "E1R", "PartVendor.CurrencyInvalid")]
    [InlineData(null, -1, "EUR", "PartVendor.UnitPriceOutOfRange")]
    public void AddVendor_refuses_invalid_details(
        string? url,
        int? unitPrice,
        string? currency,
        string expectedCode
    )
    {
        var part = CreatePart();

        var result = part.AddVendor(
            Vendor.Create("TME").Value,
            url: url,
            unitPrice: unitPrice,
            currency: currency
        );

        Assert.Equal(expectedCode, Assert.Single(result.Errors).Code);
        Assert.Empty(part.Vendors);
    }

    [Fact]
    public void Substitutes_work_both_ways_and_share_their_stock()
    {
        var (first, second, third) = (CreatePart(), CreatePart(), CreatePart());

        Assert.False(first.AddSubstitute(second).IsError);
        Assert.False(second.AddSubstitute(third).IsError);
        // Again, which changes nothing.
        Assert.Null(third.AddSubstitute(first).Value);

        Assert.Equal([second, third], first.Substitutes);
        Assert.Equal([first, second], third.Substitutes);
        Assert.Equal(36, second.PooledStock.Units);
        Assert.Equal(first.PoolId, third.PoolId);
    }

    [Fact]
    public void Two_groups_of_substitutes_become_one()
    {
        var parts = Enumerable.Range(0, 4).Select(_ => CreatePart()).ToList();
        parts[0].AddSubstitute(parts[1]);
        parts[2].AddSubstitute(parts[3]);
        var other = parts[2].SubstituteGroup;

        var emptied = parts[0].AddSubstitute(parts[2]).Value;

        Assert.Same(other, emptied);
        Assert.Empty(emptied!.Parts);
        Assert.Equal(3, parts[3].Substitutes.Count());
    }

    [Fact]
    public void A_removed_substitute_leaves_the_others_together()
    {
        var (first, second, third) = (CreatePart(), CreatePart(), CreatePart());
        first.AddSubstitute(second);
        first.AddSubstitute(third);

        Assert.Null(second.RemoveFromSubstitutes());
        Assert.Empty(second.Substitutes);
        Assert.Equal([third], first.Substitutes);

        Assert.NotNull(first.RemoveFromSubstitutes());
        Assert.Null(third.SubstituteGroupId);
        Assert.Null(third.RemoveFromSubstitutes());
    }

    [Fact]
    public void A_part_is_no_substitute_for_itself()
    {
        var part = CreatePart();

        Assert.Equal(PartErrors.SubstituteForItself, part.AddSubstitute(part).FirstError);
    }

    [Theory]
    [InlineData("Capacitor: ceramic; MLCC; 10uF; 16V; X5R; ±20%; SMD; 0603", "0603", true)]
    [InlineData("capacitor: ceramic; mlcc; 10uF; 16V", null, true)]
    [InlineData(
        "Capacitor: ceramic; MLCC; 10uF; 16V; X5R; ±20%; SMD; 0603; -55÷85°C",
        "0603",
        true
    )]
    [InlineData("Capacitor: ceramic; MLCC; 10uF; 25V; X5R; ±20%; SMD; 0603", "0603", false)]
    [InlineData("Capacitor: ceramic; MLCC; 10uF; 16V; X5R; ±20%; SMD; 0603", "0805", false)]
    [InlineData("Capacitor: tantalum; 10uF; 16VDC; SMD; A; 1206; ±20%; T491", "1206", false)]
    [InlineData("Capacitor: ceramic; SMD", "0603", false)]
    public void Similar_parts_list_the_same_parameters(string name, string? package, bool alike)
    {
        const string Needed = "Capacitor: ceramic; MLCC; 10uF; 16V; X5R; ±20%; SMD; 0603";

        Assert.Equal(alike, PartSimilarity.AreAlike(Needed, "0603", name, package));
        Assert.Equal(alike, PartSimilarity.AreAlike(name, package, Needed, "0603"));
    }
}
