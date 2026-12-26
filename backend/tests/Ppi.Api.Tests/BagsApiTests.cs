using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Parts;
using Ppi.Application.Scan;

namespace Ppi.Api.Tests;

// In the same collection as the import tests, because both change the shared key and the fake TME.
[Collection("TME")]
public sealed class BagsApiTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _client = api.CreateClient();

    // Tests share a database, so each one uses a number nobody else has.
    private readonly string _number = $"GEN-{Guid.NewGuid():N}";

    private string Label =>
        $"QTY:100 PN:{_number}-TME PO:{_number}/3 MFR:WALSIN MPN:{_number} RoHS";

    public async ValueTask InitializeAsync() =>
        (
            await _client.PutAsJsonAsync(
                "/api/settings/vendor-keys/tme",
                new { token = FakeTme.Token, secret = FakeTme.Secret },
                Cancel
            )
        ).EnsureSuccessStatusCode();

    public ValueTask DisposeAsync()
    {
        api.Tme.Failure = null;
        return ValueTask.CompletedTask;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Adds_a_new_part_and_then_more_of_it()
    {
        var scanned = await ReadAsync(Label);
        Assert.Null(scanned.Existing);
        Assert.Null(scanned.Problem);
        Assert.Equal(100, scanned.Label.Quantity);
        Assert.Equal(0.0123m, scanned.NewPart!.Vendors![0]!.UnitPrice);
        Assert.Equal(new(0.0123m, "EUR"), scanned.Price);

        var added = await ReceiveAsync(new(Label, null, scanned.NewPart, 100, "Drawer 3"));
        Assert.Equal(100, added.QuantityInStock);
        Assert.Equal("Drawer 3", added.Location);

        var next = Label.Replace("/3", "/4");
        var again = await ReadAsync(next);
        Assert.Equal(added.Id, again.Existing!.Id);
        Assert.Null(again.NewPart);
        Assert.Equal(new(0.0123m, "EUR"), again.Price);
        var reel = await ReadAsync(next.Replace("QTY:100", "QTY:5000"));
        Assert.Equal(new(0.0071m, "EUR"), reel.Price);
        Assert.Empty(again.ReceivedBefore);
        var more = await ReceiveAsync(new(next, added.Id, null, 40, "Drawer 4"));
        Assert.Equal((added.Id, 140, "Drawer 4"), (more.Id, more.QuantityInStock, more.Location));
    }

    [Fact]
    public async Task Asks_before_adding_the_same_bag_twice()
    {
        ReceiveBagCommand command = new(Label, null, null, 100, null);
        var part = await ReceiveAsync(command);

        Assert.Equal(100, Assert.Single((await ReadAsync(Label)).ReceivedBefore).Quantity);
        var refused = await _client.PostAsJsonAsync("/api/bags", command, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);

        var allowed = await ReceiveAsync(command with { Again = true });
        Assert.Equal((part.Id, 200), (allowed.Id, allowed.QuantityInStock));

        // The part's bags go with it.
        (await _client.DeleteAsync($"/api/parts/{part.Id}", Cancel)).EnsureSuccessStatusCode();
        Assert.Empty((await ReadAsync(Label)).ReceivedBefore);
    }

    [Fact]
    public async Task Averages_the_price_of_each_bag()
    {
        ReceiveBagCommand command = new(Label, null, null, 100, null);
        var part = await ReceiveAsync(command with { UnitPrice = 0.02m, Currency = "eur" });
        Assert.Equal(
            (0.02m, "EUR", false),
            (part.AverageCost, part.CostCurrency, part.CostIsEstimated)
        );

        part = await ReceiveAsync(
            command with
            {
                Quantity = 300,
                Again = true,
                UnitPrice = 0.01m,
                Currency = "EUR",
            }
        );
        Assert.Equal((0.0125m, false), (part.AverageCost, part.CostIsEstimated));

        // Nobody said what this one cost, so it counts at the average.
        api.Tme.Failure = HttpStatusCode.InternalServerError;
        Assert.Null((await ReadAsync(Label)).Price);
        part = await ReceiveAsync(command with { Again = true });
        Assert.Equal(
            (500, 0.0125m, true),
            (part.QuantityInStock, part.AverageCost, part.CostIsEstimated)
        );

        var purchases = await _client.GetFromJsonAsync<List<PurchaseDto>>(
            $"/api/parts/{part.Id}/purchases",
            Cancel
        );
        Assert.Equal(
            [(300, 0.01m), (100, 0.02m)],
            purchases!.Select(p => (p.Quantity, p.UnitPrice))
        );
    }

    [Fact]
    public async Task Uses_the_label_when_TME_does_not_answer()
    {
        api.Tme.Failure = HttpStatusCode.InternalServerError;

        var scanned = await ReadAsync(Label);

        Assert.NotNull(scanned.Problem);
        Assert.Equal(_number, scanned.NewPart!.Name);
        Assert.Equal("WALSIN", scanned.NewPart.Manufacturer);
        Assert.Equal($"{_number}-TME", scanned.NewPart.Vendors![0]!.Sku);
    }

    [Fact]
    public async Task Rejects_codes_that_are_not_labels()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/bags/read",
            new { text = "hello" },
            Cancel
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<ScannedBagDto> ReadAsync(string text)
    {
        var response = await _client.PostAsJsonAsync("/api/bags/read", new { text }, Cancel);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ScannedBagDto>(Cancel))!;
    }

    private async Task<PartDto> ReceiveAsync(ReceiveBagCommand command)
    {
        var response = await _client.PostAsJsonAsync("/api/bags", command, Cancel);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PartDto>(Cancel))!;
    }
}
