using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ppi.Application.Import;
using Ppi.Application.Parts;
using Ppi.Application.Settings;

namespace Ppi.Api.Tests;

public sealed class ImportApiTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _client = api.CreateClient();

    // The key and the fake TME are shared by the tests in this class, which run one after another.
    public async ValueTask InitializeAsync() => await SaveKeyAsync(FakeTme.Token, FakeTme.Secret);

    public ValueTask DisposeAsync()
    {
        api.Tme.Failure = null;
        return ValueTask.CompletedTask;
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
        var saved = await _client.GetFromJsonAsync<List<PartDto>>(
            $"/api/parts?search={number}",
            Cancel
        );
        Assert.Empty(saved!);
    }

    [Fact]
    public async Task Explains_a_missing_or_rejected_key()
    {
        await SaveKeyAsync(FakeTme.Token, "wrong");
        Assert.Equal(["TME rejected your key. Check it in Settings."], await LookUpErrorsAsync());

        var deleted = await _client.DeleteAsync("/api/settings/tme-key", Cancel);
        var key = await _client.GetFromJsonAsync<TmeKeyDto>("/api/settings/tme-key", Cancel);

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
        var read = await _client.GetStringAsync("/api/settings/tme-key", Cancel);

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
            "/api/settings/tme-key",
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
            new { numbers = Enumerable.Range(0, 101).Select(i => $"N{i}") },
            Cancel
        );

        Assert.Equal(["Enter at least one part number."], await MessagesAsync(empty));
        Assert.Equal(["Import at most 100 parts at a time."], await MessagesAsync(tooLong));
    }

    private async Task<HttpResponseMessage> SaveKeyAsync(string token, string secret)
    {
        var response = await _client.PutAsJsonAsync(
            "/api/settings/tme-key",
            new { token, secret },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    private async Task<List<PartLookupDto>> LookUpAsync(params string[] numbers)
    {
        var response = await _client.PostAsJsonAsync("/api/parts/lookup", new { numbers }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<PartLookupDto>>(Cancel))!;
    }

    private async Task<List<string>> LookUpErrorsAsync()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/parts/lookup",
            new { numbers = new[] { "X" } },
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
