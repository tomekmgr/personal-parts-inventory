using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ppi.Application.Import;
using Ppi.Application.Parts;
using Ppi.Application.Projects;
using Ppi.Application.Settings;
using Ppi.Domain;

namespace Ppi.Api.Tests;

[Collection("TME")]
public sealed class ImportApiTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _client = api.CreateClient();

    // The key and the fake TME are shared by the tests in this collection, which run one after another.
    public async ValueTask InitializeAsync() => await SaveKeyAsync(FakeTme.Token, FakeTme.Secret);

    public async ValueTask DisposeAsync()
    {
        api.Tme.Failure = null;
        api.Tme.Vat = FakeTme.GrossPrices;
        await SavePriceSettingsAsync(true, null);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    // Tests share a database, so each one uses numbers nobody else has.
    private static string UniqueNumber() => $"GEN-{Guid.NewGuid():N}";

    [Fact]
    public async Task Looks_up_a_part_with_its_price()
    {
        var found = Assert.Single(await LookUpAsync("cl10a105ka8nnnc"));

        Assert.Equal("cl10a105ka8nnnc", found.Number);
        var part = Assert.Single(found.Matches).Part;
        Assert.Equal("Capacitor: ceramic; MLCC; 1uF; 25V; X5R; ±10%; SMD; 0603", part.Name);
        Assert.Equal("CL10A105KA8NNNC", part.ManufacturerPartNumber);
        Assert.Equal("SAMSUNG", part.Manufacturer);
        Assert.Equal("MLCC SMD capacitors", part.Category);
        Assert.Equal("0603", part.Package);
        var vendor = Assert.Single(part.Vendors!)!;
        Assert.Equal("TME", vendor.VendorName);
        Assert.Equal("CL10A105KA8NNNC", vendor.Sku);
        Assert.Equal(0.0123m, vendor.UnitPrice);
        Assert.Equal("EUR", vendor.Currency);
    }

    [Fact]
    public async Task Prices_parts_that_are_already_in_the_inventory()
    {
        var number = UniqueNumber();
        PartInput input = new()
        {
            Name = number,
            QuantityInStock = 1000,
            Vendors = [new() { VendorName = "TME", Sku = $"{number}-TME" }],
        };
        var created = await _client.PostAsJsonAsync("/api/parts", input, Cancel);
        var part = (await created.Content.ReadFromJsonAsync<PartDto>(Cancel))!;
        // TME doesn't know this one. It must not keep the others from getting a price.
        await _client.PostAsJsonAsync(
            "/api/parts",
            input with
            {
                Vendors = [new() { VendorName = "TME", Sku = UniqueNumber() }],
            },
            Cancel
        );

        var prices = await _client.GetFromJsonAsync<List<PartPriceDto>>(
            "/api/vendors/tme/prices",
            Cancel
        );
        Assert.Equal(
            new PartPriceDto(part.Id, 0.0071m, "EUR"),
            Assert.Single(prices!, p => p.PartId == part.Id)
        );

        var saved = await _client.PutAsJsonAsync(
            "/api/parts/costs",
            new CorrectCostsCommand([new(part.Id, 0.0071m, "eur")]),
            Cancel
        );
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        part = (await _client.GetFromJsonAsync<PartDto>($"/api/parts/{part.Id}", Cancel))!;
        Assert.Equal(
            (1000, 0.0071m, "EUR", false),
            (part.QuantityInStock, part.AverageCost, part.CostCurrency, part.CostIsEstimated)
        );

        // One wrong price keeps all of them from being saved.
        var wrong = await _client.PutAsJsonAsync(
            "/api/parts/costs",
            new CorrectCostsCommand([new(part.Id, 5m, "EUR"), new(part.Id, -1m, "EUR")]),
            Cancel
        );
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        part = (await _client.GetFromJsonAsync<PartDto>($"/api/parts/{part.Id}", Cancel))!;
        Assert.Equal(0.0071m, part.AverageCost);
    }

    [Theory]
    // The fake TME asks 0.0123 for the smallest amount.
    [InlineData(true, null, "\"type\": \"NET\", \"tax\": { \"rate\": \"23\" }", 0.015129)]
    [InlineData(true, null, "\"type\": \"NET\", \"tax\": { \"rate\": 23 }", 0.015129)]
    [InlineData(true, null, "\"type\": \"GROSS\"", 0.0123)]
    [InlineData(false, 8, "\"type\": \"GROSS\", \"tax\": { \"rate\": 23 }", 0.01)]
    [InlineData(false, 23, "\"type\": \"GROSS\", \"tax\": null", 0.01)]
    [InlineData(false, 23, "\"type\": \"NET\"", 0.0123)]
    // Nobody knows the rate, so there is no price that could be right.
    [InlineData(true, null, "\"type\": \"NET\", \"tax\": { \"rate\": \"exempt\" }", null)]
    public async Task Converts_prices_to_what_the_user_chose(
        bool includeVat,
        int? vatRate,
        string answer,
        double? expected
    )
    {
        api.Tme.Vat = answer;
        await SavePriceSettingsAsync(includeVat, vatRate);

        var found = Assert.Single(await LookUpAsync(UniqueNumber()));

        var vendor = Assert.Single(Assert.Single(found.Matches).Part.Vendors!)!;
        Assert.Equal((decimal?)expected, vendor.UnitPrice);
        Assert.Equal(expected is null ? null : "EUR", vendor.Currency);
    }

    [Fact]
    public async Task Updates_the_TME_prices_of_parts_in_the_inventory()
    {
        var number = UniqueNumber();
        PartInput input = new()
        {
            Name = number,
            QuantityInStock = 1000,
            AverageCost = 5,
            CostCurrency = "EUR",
            Vendors =
            [
                new()
                {
                    VendorName = "Mouser",
                    Sku = number,
                    UnitPrice = 7,
                    Currency = "USD",
                },
                new()
                {
                    VendorName = "TME",
                    Sku = $"{number}-TME",
                    UnitPrice = 9,
                    Currency = "PLN",
                },
                // TME doesn't know this one, so it keeps its price.
                new()
                {
                    VendorName = "TME",
                    Sku = number,
                    UnitPrice = 3,
                    Currency = "PLN",
                },
            ],
        };
        var created = await _client.PostAsJsonAsync("/api/parts", input, Cancel);
        var id = (await created.Content.ReadFromJsonAsync<PartDto>(Cancel))!.Id;
        api.Tme.Vat = "\"type\": \"NET\", \"tax\": { \"rate\": 23 }";

        var response = await _client.PostAsync("/api/vendors/tme/prices", null, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<UpdatedVendorPricesDto>(Cancel))!;
        // Other tests leave parts too.
        Assert.True(updated is { Updated: >= 1, NotFound: >= 1 });
        var part = (await _client.GetFromJsonAsync<PartDto>($"/api/parts/{id}", Cancel))!;
        Assert.Equal(
            [(7m, "USD"), (0.015129m, "EUR"), (3m, "PLN")],
            part.Vendors.Select(v => (v.UnitPrice!.Value, v.Currency!))
        );
        Assert.Equal((5m, "EUR"), (part.AverageCost, part.CostCurrency));
    }

    [Fact]
    public async Task Explains_that_a_vendor_has_no_catalog()
    {
        HttpResponseMessage[] responses =
        [
            await _client.PostAsync("/api/vendors/Mouser/prices", null, Cancel),
            await _client.GetAsync("/api/vendors/Mouser/prices", Cancel),
            await _client.PostAsJsonAsync(
                "/api/parts/lookup",
                new { vendor = "Mouser", numbers = new[] { "X" } },
                Cancel
            ),
            await _client.PutAsJsonAsync(
                "/api/settings/vendor-keys/Mouser",
                new { token = "a", secret = "b" },
                Cancel
            ),
        ];

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(
                ["The app can't fetch parts from \"Mouser\"."],
                await MessagesAsync(response)
            );
        }
    }

    [Fact]
    public async Task Saves_the_price_settings_and_needs_a_rate_to_take_VAT_off()
    {
        await SavePriceSettingsAsync(false, 23);

        var wrong = await _client.PutAsJsonAsync(
            "/api/settings/prices",
            new SavePriceSettingsCommand(false, null),
            Cancel
        );

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal([PriceSettingsErrors.VatRateRequired.Description], await MessagesAsync(wrong));
        var settings = await _client.GetFromJsonAsync<PriceSettingsDto>(
            "/api/settings/prices",
            Cancel
        );
        Assert.Equal(new PriceSettingsDto(false, 23), settings);
    }

    [Fact]
    public async Task Finds_parts_by_the_vendors_symbol_and_reports_unknown_numbers()
    {
        var number = UniqueNumber();

        var found = await LookUpAsync($"{number}-TME", "NOPE", " ", "nope");

        Assert.Equal([$"{number}-TME", "NOPE"], found.Select(f => f.Number));
        Assert.Equal(number, Assert.Single(found[0].Matches).Part.ManufacturerPartNumber);
        Assert.Empty(found[1].Matches);
    }

    [Fact]
    public async Task Links_to_the_vendors_page_even_when_the_symbol_has_special_characters()
    {
        var number = UniqueNumber();

        var found = Assert.Single(await LookUpAsync($"{number}/OT-5%"));

        Assert.Equal(
            $"https://www.tme.eu/en/details/{number.ToLowerInvariant()}_ot-5%25-tme/",
            Assert.Single(found.Matches).Part.Vendors![0]!.Url
        );
    }

    [Fact]
    public async Task Looks_up_more_numbers_than_fit_in_one_request()
    {
        var numbers = Enumerable.Range(0, 60).Select(_ => UniqueNumber()).ToArray();

        var found = await LookUpAsync(numbers);

        Assert.Equal(60, found.Count);
        Assert.All(
            found,
            f => Assert.NotNull(Assert.Single(f.Matches).Part.Vendors![0]!.UnitPrice)
        );
    }

    [Fact]
    public async Task Imports_what_was_looked_up_and_then_finds_it_in_the_inventory()
    {
        string[] numbers = [UniqueNumber(), UniqueNumber()];
        var parts = (await LookUpAsync(numbers))
            .Select(f => f.Matches[0].Part with { QuantityInStock = 25 })
            .ToList();

        // Both parts are from the same vendor, which must not be created twice.
        parts = parts.ConvertAll(p =>
            p with
            {
                Vendors = [p.Vendors![0]! with { VendorName = $"Shop {numbers[0]}" }],
            }
        );
        var response = await _client.PostAsJsonAsync("/api/parts/import", new { parts }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var added = (await response.Content.ReadFromJsonAsync<List<PartDto>>(Cancel))!;
        Assert.Equal(numbers, added.Select(p => p.ManufacturerPartNumber));
        Assert.Equal(added[0].Vendors[0].VendorId, added[1].Vendors[0].VendorId);
        Assert.All(added, p => Assert.Equal(25, p.QuantityInStock));

        var again = await LookUpAsync(numbers);
        Assert.Equal(
            added.Select(p => (Guid?)p.Id),
            again.Select(f => f.Matches[0].ExistingPartId)
        );
    }

    [Fact]
    public async Task Imports_nothing_when_one_part_is_wrong()
    {
        var number = UniqueNumber();
        var good = new
        {
            name = "Good",
            manufacturerPartNumber = number,
            quantityInStock = 1,
        };

        var repeated = await _client.PostAsJsonAsync(
            "/api/parts/import",
            new
            {
                parts = new[]
                {
                    good,
                    good with
                    {
                        manufacturerPartNumber = number.ToLowerInvariant(),
                    },
                },
            },
            Cancel
        );
        var negative = await _client.PostAsJsonAsync(
            "/api/parts/import",
            new
            {
                parts = new[]
                {
                    good,
                    new
                    {
                        name = "Bad",
                        manufacturerPartNumber = "BAD-1",
                        quantityInStock = -1,
                    },
                },
            },
            Cancel
        );

        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.Contains(
            "BAD-1: The quantity in stock can't be negative.",
            await MessagesAsync(negative)
        );
        var saved = await _client.GetFromJsonAsync<PartsPageDto>(
            $"/api/parts?search={number}",
            Cancel
        );
        Assert.Empty(saved!.Items);
    }

    [Fact]
    public async Task Explains_a_missing_or_rejected_key()
    {
        await SaveKeyAsync(FakeTme.Token, "wrong");
        Assert.Equal(["TME rejected your key. Check it in Settings."], await LookUpErrorsAsync());

        var deleted = await _client.DeleteAsync("/api/settings/vendor-keys/tme", Cancel);
        var key = await _client.GetFromJsonAsync<VendorKeyDto>(
            "/api/settings/vendor-keys/tme",
            Cancel
        );

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.False(key!.IsSet);
        Assert.Equal(
            ["The app has no TME key yet. Add yours in Settings."],
            await LookUpErrorsAsync()
        );
    }

    [Fact]
    public async Task Never_sends_the_saved_key_back()
    {
        var saved = await SaveKeyAsync(" a-long-token-1234 ", "a-long-secret");
        var read = await _client.GetStringAsync("/api/settings/vendor-keys/tme", Cancel);

        foreach (var answer in new[] { await saved.Content.ReadAsStringAsync(Cancel), read })
        {
            Assert.Contains("\"tokenEnd\":\"1234\"", answer);
            Assert.DoesNotContain("a-long", answer);
        }
    }

    [Fact]
    public async Task Rejects_an_incomplete_key_and_keeps_the_saved_one()
    {
        var response = await _client.PutAsJsonAsync(
            "/api/settings/vendor-keys/tme",
            new { token = " " },
            Cancel
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ["Enter the token.", "Enter the application secret."],
            await MessagesAsync(response)
        );
        await LookUpAsync("CL10A105KA8NNNC");
    }

    [Theory]
    [InlineData(
        HttpStatusCode.TooManyRequests,
        "TME is limiting requests. Wait a minute, then try again."
    )]
    [InlineData(
        HttpStatusCode.InternalServerError,
        "TME didn't answer as expected. Try again later."
    )]
    public async Task Explains_when_TME_fails(HttpStatusCode status, string message)
    {
        api.Tme.Failure = status;

        Assert.Equal([message], await LookUpErrorsAsync());
    }

    [Fact]
    public async Task Rejects_an_empty_or_too_long_list()
    {
        var empty = await _client.PostAsJsonAsync("/api/parts/lookup", new { }, Cancel);
        var tooLong = await _client.PostAsJsonAsync(
            "/api/parts/lookup",
            new { vendor = "TME", numbers = Enumerable.Range(0, 101).Select(i => $"N{i}") },
            Cancel
        );

        Assert.Equal(["Enter at least one part number."], await MessagesAsync(empty));
        Assert.Equal(["Import at most 100 parts at a time."], await MessagesAsync(tooLong));
    }

    [Fact]
    public async Task Matches_bill_of_materials_lines_by_link_and_by_number()
    {
        var number = UniqueNumber();

        var matches = await MatchAsync(
            // TME writes a slash as "_" in links, and "%" is escaped.
            new(
                null,
                ["~", $"https://www.tme.eu/pl/details/{number}_ot-5%25-tme/rezystory/walsin/"]
            ),
            // The start of the number that the link is for.
            new(number[..12].ToLowerInvariant(), [LinkTo(number)]),
            new(number, []),
            new("~", ["https://www.st.com/resource/en/datasheet/lps22df.pdf"])
        );

        Assert.Empty(matches.Problems);
        Assert.DoesNotContain(matches.Lines, l => l.Conflict);
        Assert.Equal(
            $"{number}/OT-5%-TME".ToUpperInvariant(),
            Assert.Single(matches.Lines[0].Candidates).NewPart!.Vendors![0]!.Sku
        );
        Assert.Equal(number[..12].ToLowerInvariant(), matches.Lines[1].PartNumber);
        Assert.Single(matches.Lines[1].Candidates);
        Assert.Equal(
            number,
            Assert.Single(matches.Lines[2].Candidates).NewPart!.ManufacturerPartNumber
        );
        Assert.Empty(matches.Lines[3].Candidates);
        Assert.Null(matches.Lines[3].PartNumber);
    }

    [Fact]
    public async Task Reports_a_line_whose_number_and_link_are_for_different_parts()
    {
        var (number, other) = (UniqueNumber(), UniqueNumber());

        var matches = await MatchAsync(
            new(number, [LinkTo(other)]),
            new("STM32C071K6U6", [LinkTo(other)]),
            new(null, [LinkTo(number), LinkTo(other)])
        );

        Assert.All(matches.Lines, l => Assert.True(l.Conflict));
        Assert.Equal([2, 1, 2], matches.Lines.Select(l => l.Candidates.Count));
        Assert.Equal($"{other}-TME".ToUpperInvariant(), matches.Lines[0].LinkNumber);
    }

    [Fact]
    public async Task Matches_the_inventory_even_without_a_key()
    {
        var number = UniqueNumber();
        var part = (await LookUpAsync(number))[0].Matches[0].Part with { QuantityInStock = 7 };
        await _client.PostAsJsonAsync("/api/parts/import", new { parts = new[] { part } }, Cancel);
        await _client.DeleteAsync("/api/settings/vendor-keys/tme", Cancel);

        var matches = await MatchAsync(
            new(null, [LinkTo(number)]),
            new(number.ToLowerInvariant(), []),
            new("UNKNOWN-1", [])
        );

        Assert.Equal(["The app has no TME key yet. Add yours in Settings."], matches.Problems);
        Assert.Equal(7, Assert.Single(matches.Lines[0].Candidates).Existing!.QuantityInStock);
        Assert.Equal(number, matches.Lines[1].Candidates[0].Existing!.ManufacturerPartNumber);
        Assert.Empty(matches.Lines[2].Candidates);
    }

    [Fact]
    public async Task Keeps_numbers_apart_that_differ_in_the_decimal_point()
    {
        var number = UniqueNumber();

        var found = await LookUpAsync($"{number}-4.7", $"{number}-47");

        Assert.All(found, f => Assert.Single(f.Matches));
    }

    [Fact]
    public async Task Treats_a_comma_in_a_number_like_the_point_that_TME_writes()
    {
        var number = UniqueNumber();

        var matches = await MatchAsync(
            new BomLineInput($"{number},115", [LinkTo($"{number}.115")])
        );

        var line = Assert.Single(matches.Lines);
        Assert.False(line.Conflict);
        Assert.NotEmpty(line.Candidates);
    }

    private static string LinkTo(string number) =>
        $"https://www.tme.eu/pl/details/{number.ToLowerInvariant()}-tme/kondensatory/samsung/";

    private async Task<BomMatchesDto> MatchAsync(params BomLineInput[] lines)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/projects/match",
            new { vendor = "TME", lines },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BomMatchesDto>(Cancel))!;
    }

    private async Task<HttpResponseMessage> SaveKeyAsync(string token, string secret)
    {
        var response = await _client.PutAsJsonAsync(
            "/api/settings/vendor-keys/tme",
            new { token, secret },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    private async Task SavePriceSettingsAsync(bool includeVat, decimal? vatRate)
    {
        var response = await _client.PutAsJsonAsync(
            "/api/settings/prices",
            new SavePriceSettingsCommand(includeVat, vatRate),
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<List<PartLookupDto>> LookUpAsync(params string[] numbers)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/parts/lookup",
            new { vendor = "TME", numbers },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<PartLookupDto>>(Cancel))!;
    }

    private async Task<List<string>> LookUpErrorsAsync()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/parts/lookup",
            new { vendor = "TME", numbers = new[] { "X" } },
            Cancel
        );
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        return await MessagesAsync(response);
    }

    private static async Task<List<string>> MessagesAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        return
        [
            .. problem
                .GetProperty("errors")
                .EnumerateObject()
                .SelectMany(e => e.Value.EnumerateArray().Select(m => m.GetString()!)),
        ];
    }
}
