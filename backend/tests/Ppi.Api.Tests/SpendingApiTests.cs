using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Parts;
using Ppi.Application.Spending;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class SpendingApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    // Tests share a database, so each one uses names nobody else has.
    private readonly string _name = $"Spending {Guid.NewGuid():N}";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Adds_corrects_and_removes_other_spending()
    {
        ExpenseDetails details = new(new(2024, 3, 5), _name, 30.5m, "PLN");
        var created = await _client.PostAsJsonAsync("/api/spending/expenses", details, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, created.StatusCode);

        var entry = await FindAsync(2024);
        Assert.Equal((new DateOnly(2024, 3, 5), 30.5m), (entry!.Date, entry.Amount));
        Assert.Null(entry.Purchase);

        var url = $"/api/spending/expenses/{entry.Id}";
        var moved = details with { Date = new(2023, 12, 31) };
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await _client.PutAsJsonAsync(url, moved, Cancel)).StatusCode
        );
        Assert.Null(await FindAsync(2024));
        Assert.NotNull(await FindAsync(2023));
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await _client.PutAsJsonAsync(url, moved with { Name = "" }, Cancel)).StatusCode
        );

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url, Cancel)).StatusCode);
        Assert.Null(await FindAsync(2023));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(url, Cancel)).StatusCode);
    }

    [Fact]
    public async Task Keeps_what_was_paid_for_a_part_that_is_deleted()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/parts",
            new PartInput { Name = _name, QuantityInStock = 0 },
            Cancel
        );
        var part = await response.Content.ReadFromJsonAsync<PartDto>(Cancel);
        await _client.PostAsJsonAsync(
            $"/api/parts/{part!.Id}/purchases",
            new PurchaseInput(20, 1.5m, "PLN", new(2024, 5, 1)),
            Cancel
        );
        var before = await FindAsync(2024);
        Assert.Equal((30m, part.Id), (before!.Amount, before.Purchase!.PartId));

        await _client.DeleteAsync($"/api/parts/{part.Id}", Cancel);

        var after = await FindAsync(2024);
        Assert.Equal((before.Id, 30m), (after!.Id, after.Amount));
        Assert.Equal(new(null, 20, 1.5m), after.Purchase);

        var url = $"/api/spending/purchases/{after.Id}";
        var moved = await _client.PutAsJsonAsync(
            url,
            new PurchaseDateInput(new(2022, 1, 1)),
            Cancel
        );
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        Assert.NotNull(await FindAsync(2022));
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url, Cancel)).StatusCode);
        Assert.Null(await FindAsync(2022));
    }

    private async Task<SpendingEntryDto?> FindAsync(int year)
    {
        var spending = await _client.GetFromJsonAsync<SpendingDto>(
            $"/api/spending?year={year}",
            Cancel
        );
        return spending!.Entries.SingleOrDefault(e => e.Name == _name);
    }
}
