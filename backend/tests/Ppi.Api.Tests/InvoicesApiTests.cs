using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Invoices;
using Ppi.Application.Parts;
using Ppi.Application.Scan;
using Ppi.Application.Spending;

namespace Ppi.Api.Tests;

// In the same collection as the import tests, because both change the shared key and the fake TME.
[Collection("TME")]
public sealed class InvoicesApiTests(ApiFixture api) : IAsyncLifetime
{
    private readonly HttpClient _client = api.CreateClient();

    // Tests share a database, so each one uses numbers nobody else has.
    private readonly string _number = $"GEN-{Guid.NewGuid():N}";

    private InvoiceItem Item(int item = 1) =>
        new($"INV-{_number}", $"{item}", _number, $"{_number}-TME", _number, "WALSIN", "Resistor");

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
    public async Task Adds_a_new_part_that_is_on_two_lines()
    {
        var read = await ReadAsync(Item(1), Item(2));
        Assert.Null(read.Problem);
        Assert.All(read.Items, i => Assert.Equal($"Part {_number}", i.NewPart!.Name));
        Assert.All(read.Items, i => Assert.Equal((false, 0), (i.AddedBefore, i.Scanned)));

        var parts = await ImportAsync(
            new(Item(1), null, read.Items[0].NewPart, 100, "Drawer 3", 0.02m, "PLN"),
            new(Item(2), null, read.Items[1].NewPart, 300, null, 0.01m, "PLN")
        );

        var part = Assert.Single(parts);
        Assert.Equal((400, "Drawer 3"), (part.QuantityInStock, part.Location));
        Assert.Equal((0.0125m, "PLN"), (part.AverageCost, part.CostCurrency));

        var again = await ReadAsync(Item(1), Item(2), Item(3));
        Assert.Equal([true, true, false], again.Items.Select(i => i.AddedBefore));
        Assert.All(again.Items, i => Assert.Equal(part.Id, i.Existing!.Id));
    }

    [Fact]
    public async Task Refuses_an_item_that_was_added_before()
    {
        InvoiceItemToAdd item = new(Item(), null, null, 100, null, 0.02m, "PLN");
        var part = Assert.Single(await ImportAsync(item));

        // The second item is new, but nothing is saved when another one is refused.
        var refused = await SendAsync(
            item with
            {
                PartId = part.Id,
            },
            item with
            {
                PartId = part.Id,
                Item = Item(2),
            }
        );

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(100, (await ReadAsync(Item(2))).Items[0].Existing!.QuantityInStock);
    }

    [Fact]
    public async Task Counts_items_and_delivery_as_spending_on_the_date_of_the_invoice()
    {
        DateOnly issued = new(2021, 6, 29);
        InvoiceItemToAdd item = new(NamedItem, null, null, 60, null, 0.5m, "PLN", issued, 100);
        InvoiceCost delivery = new(
            $"INV-{_number}",
            "9",
            $"Delivery {_number}",
            17.1m,
            "PLN",
            issued
        );
        var part = Assert.Single(await ImportWithCostsAsync([item], [delivery]));

        Assert.Equal(60, part.QuantityInStock);
        Assert.Equal([17.1m, 50m], (await SpentAsync(2021)).Select(e => e.Amount).Order());
        var read = await ReadWithCostsAsync(
            [Item()],
            [delivery, delivery with { ItemNumber = "10" }]
        );
        Assert.Equal((true, issued), (read.Items[0].AddedBefore, read.Items[0].BoughtOn));
        Assert.Equal([true, false], read.CostsAddedBefore);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await SendWithCostsAsync([], [delivery])).StatusCode
        );

        // After the part is deleted, its item can be imported again. The money counts only once.
        await _client.DeleteAsync($"/api/parts/{part.Id}", Cancel);
        Assert.Equal(2, (await SpentAsync(2021)).Count);
        await ImportWithCostsAsync([item], []);
        Assert.Equal([17.1m, 50m], (await SpentAsync(2021)).Select(e => e.Amount).Order());
    }

    [Fact]
    public async Task Gives_imported_items_the_date_of_their_invoice()
    {
        await ImportAsync(new InvoiceItemToAdd(NamedItem, null, null, 100, null, 0.02m, "PLN"));

        var response = await _client.PutAsJsonAsync(
            "/api/invoices/dates",
            new DateInvoicePurchasesCommand([
                new($"INV-{_number}", "1", new(2020, 2, 3)),
                new($"INV-{_number}", "2", new(2020, 2, 3)),
            ]),
            Cancel
        );

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(new DateOnly(2020, 2, 3), (await ReadAsync(Item())).Items[0].BoughtOn);
        Assert.Equal(2m, Assert.Single(await SpentAsync(2020)).Amount);
    }

    /// <summary>An item whose part can be found by name in the spending.</summary>
    private InvoiceItem NamedItem => Item() with { Description = $"Resistor {_number}" };

    private async Task<List<SpendingEntryDto>> SpentAsync(int year) =>
        [
            .. (
                await _client.GetFromJsonAsync<SpendingDto>($"/api/spending?year={year}", Cancel)
            )!.Entries.Where(e => e.Name.Contains(_number)),
        ];

    [Fact]
    public async Task Knows_the_bags_that_were_scanned()
    {
        await ScanAsync(false, 60);
        await ScanAsync(true, 35);

        Assert.Equal((false, 95), Status(await ReadAsync(Item())));
        var otherOrder = Item() with { OrderNumber = "other" };
        Assert.Equal((false, 0), Status(await ReadAsync(otherOrder)));

        static (bool, int) Status(ReadInvoicesDto read) =>
            (read.Items[0].AddedBefore, read.Items[0].Scanned);
    }

    [Fact]
    public async Task Scanning_a_bag_warns_about_the_imported_invoice()
    {
        await ImportAsync(new InvoiceItemToAdd(Item(), null, null, 100, null, null, null));

        var response = await _client.PostAsJsonAsync(
            "/api/bags/read",
            new { text = Label },
            Cancel
        );
        var bag = await response.Content.ReadFromJsonAsync<ScannedBagDto>(Cancel);
        var before = Assert.Single(bag!.ReceivedBefore);
        Assert.Equal((100, true), (before.Quantity, before.FromInvoice));

        Assert.Equal(HttpStatusCode.Conflict, (await SendBagAsync(false, 100)).StatusCode);
    }

    [Fact]
    public async Task Uses_the_file_when_TME_does_not_answer()
    {
        api.Tme.Failure = HttpStatusCode.InternalServerError;

        var read = await ReadAsync(Item());

        Assert.NotNull(read.Problem);
        var part = read.Items[0].NewPart!;
        Assert.Equal(
            ("Resistor", _number, "WALSIN"),
            (part.Name, part.ManufacturerPartNumber, part.Manufacturer)
        );
        Assert.Equal($"{_number}-TME", part.Vendors![0]!.Sku);
    }

    [Fact]
    public async Task Names_the_part_that_is_wrong_and_saves_nothing()
    {
        var response = await SendAsync(
            new InvoiceItemToAdd(Item(1), null, null, 100, null, null, null),
            new InvoiceItemToAdd(Item(2), null, null, 0, null, null, null)
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"{_number}-TME: ", await response.Content.ReadAsStringAsync(Cancel));
        Assert.Null((await ReadAsync(Item(1))).Items[0].Existing);
    }

    private Task<ReadInvoicesDto> ReadAsync(params InvoiceItem[] items) =>
        ReadWithCostsAsync(items, []);

    private async Task<ReadInvoicesDto> ReadWithCostsAsync(InvoiceItem[] items, InvoiceCost[] costs)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/invoices/read",
            new
            {
                vendor = "TME",
                items,
                costs,
            },
            Cancel
        );
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ReadInvoicesDto>(Cancel))!;
    }

    private Task<HttpResponseMessage> SendAsync(params InvoiceItemToAdd[] items) =>
        SendWithCostsAsync(items, []);

    private Task<HttpResponseMessage> SendWithCostsAsync(
        InvoiceItemToAdd[] items,
        InvoiceCost[] costs
    ) =>
        _client.PostAsJsonAsync(
            "/api/invoices",
            new
            {
                vendor = "TME",
                items,
                costs,
            },
            Cancel
        );

    private Task<List<PartDto>> ImportAsync(params InvoiceItemToAdd[] items) =>
        ImportWithCostsAsync(items, []);

    private async Task<List<PartDto>> ImportWithCostsAsync(
        InvoiceItemToAdd[] items,
        InvoiceCost[] costs
    )
    {
        var response = await SendWithCostsAsync(items, costs);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<PartDto>>(Cancel))!;
    }

    private Task<HttpResponseMessage> SendBagAsync(bool again, int quantity) =>
        _client.PostAsJsonAsync(
            "/api/bags",
            new ReceiveBagCommand(Label, null, null, quantity, null, again),
            Cancel
        );

    private async Task ScanAsync(bool again, int quantity) =>
        (await SendBagAsync(again, quantity)).EnsureSuccessStatusCode();
}
