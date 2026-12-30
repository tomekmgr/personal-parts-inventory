using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Parts;
using Ppi.Application.Vendors;
using Ppi.Domain;
using Ppi.Infrastructure;

namespace Ppi.Api.Tests;

public sealed class PartsApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    // Tests share a database, so each one uses names nobody else has.
    private static string Unique(string name) => $"{name} {Guid.NewGuid():N}";

    [Fact]
    public async Task Creates_a_part_with_several_vendors_and_reads_it_back()
    {
        var name = Unique("NE555 timer");
        var created = await CreateAsync(
            new
            {
                name = $"  {name} ",
                manufacturerPartNumber = "NE555P",
                manufacturer = "Texas Instruments",
                category = "IC",
                package = "DIP-8",
                location = "Drawer 3",
                notes = " ",
                quantityInStock = 12,
                vendors = new object[]
                {
                    new
                    {
                        vendorName = "Mouser",
                        sku = "595-NE555P",
                        url = "https://www.mouser.com/x",
                        unitPrice = 0.4321m,
                        currency = "eur",
                    },
                    new { vendorName = "TME", sku = "NE555P" },
                },
            }
        );

        var part = await _client.GetFromJsonAsync<PartDto>($"/api/parts/{created.Id}", Cancel);

        Assert.NotNull(part);
        Assert.Equal(name, part.Name);
        Assert.Equal("DIP-8", part.Package);
        Assert.Null(part.Notes);
        Assert.Equal(12, part.QuantityInStock);
        Assert.Equal(["Mouser", "TME"], part.Vendors.Select(v => v.VendorName));
        Assert.Equal(0.4321m, part.Vendors[0].UnitPrice);
        Assert.Equal("EUR", part.Vendors[0].Currency);
        Assert.Null(part.Vendors[1].UnitPrice);
    }

    [Fact]
    public async Task Updates_a_part_and_replaces_its_vendors()
    {
        var created = await CreateAsync(
            new
            {
                name = Unique("10k resistor"),
                quantityInStock = 100,
                vendors = new[]
                {
                    new { vendorName = "Mouser", sku = "A" },
                    new { vendorName = "TME", sku = "B" },
                },
            }
        );
        var newName = Unique("10k resistor 1%");

        var response = await _client.PutAsJsonAsync(
            $"/api/parts/{created.Id}",
            new
            {
                name = newName,
                quantityInStock = 75,
                vendors = new[]
                {
                    new { vendorName = "TME", sku = "B2" },
                    new { vendorName = "TME", sku = "B-REEL" },
                    new { vendorName = "LCSC", sku = "C1" },
                },
            },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var part = await _client.GetFromJsonAsync<PartDto>($"/api/parts/{created.Id}", Cancel);
        Assert.Equal(newName, part!.Name);
        Assert.Equal(75, part.QuantityInStock);
        Assert.Equal(created.CreatedAt, part.CreatedAt, TimeSpan.FromMilliseconds(1));
        Assert.True(part.UpdatedAt > created.UpdatedAt);
        Assert.Equal(["B2", "B-REEL", "C1"], part.Vendors.Select(v => v.Sku));
    }

    [Fact]
    public async Task Uses_a_vendor_that_another_request_adds_at_the_same_time()
    {
        var name = Unique("Shop");
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PpiDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Cancel);
        db.Vendors.Add(Vendor.Create(name).Value);
        await db.SaveChangesAsync(Cancel);

        // The request can't see that vendor yet, so it adds its own, and waits for this transaction.
        var creating = CreateAsync(
            new
            {
                name = Unique("Resistor"),
                quantityInStock = 1,
                vendors = new[]
                {
                    new { vendorName = name.ToUpperInvariant(), sku = "A" },
                    new { vendorName = name, sku = "B" },
                    new { vendorName = Unique("Other shop"), sku = "C" },
                },
            }
        );
        while (
            !creating.IsCompleted
            && await db
                .Database.SqlQuery<int>(
                    $"SELECT count(*)::int AS \"Value\" FROM pg_locks WHERE NOT granted AND locktype = 'transactionid'"
                )
                .SingleAsync(Cancel) == 0
        )
        {
            await Task.Delay(20, Cancel);
        }

        Assert.False(creating.IsCompleted);
        await transaction.CommitAsync(Cancel);

        var part = await creating;
        Assert.Equal([name, name], part.Vendors.Take(2).Select(v => v.VendorName));
        var read = await _client.GetFromJsonAsync<PartDto>($"/api/parts/{part.Id}", Cancel);
        Assert.Equal(["A", "B", "C"], read!.Vendors.Select(v => v.Sku));
        Assert.Equal(name, read.Vendors[0].VendorName);
    }

    [Fact]
    public async Task Removes_a_part_but_keeps_the_vendor()
    {
        var vendor = Unique("Shop");
        var created = await CreateAsync(
            new
            {
                name = Unique("LED"),
                quantityInStock = 1,
                vendors = new[] { new { vendorName = vendor } },
            }
        );

        var deleted = await _client.DeleteAsync($"/api/parts/{created.Id}", Cancel);
        var read = await _client.GetAsync($"/api/parts/{created.Id}", Cancel);
        var vendors = await _client.GetFromJsonAsync<List<VendorDto>>("/api/vendors", Cancel);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Contains(vendors!, v => v.Name == vendor);
    }

    [Fact]
    public async Task Reuses_a_vendor_whatever_the_letter_case()
    {
        var vendor = Unique("Farnell");
        var first = await CreateAsync(
            new
            {
                name = Unique("A"),
                quantityInStock = 1,
                vendors = new[] { new { vendorName = vendor } },
            }
        );
        var second = await CreateAsync(
            new
            {
                name = Unique("B"),
                quantityInStock = 1,
                vendors = new[] { new { vendorName = vendor.ToUpperInvariant() } },
            }
        );

        Assert.Equal(first.Vendors[0].VendorId, second.Vendors[0].VendorId);
        Assert.Equal(vendor, second.Vendors[0].VendorName);
    }

    [Fact]
    public async Task Search_matches_part_and_vendor_text_literally()
    {
        var tag = Guid.NewGuid().ToString("N");
        await CreateAsync(new { name = $"{tag} 100% cotton", quantityInStock = 1 });
        await CreateAsync(
            new
            {
                name = $"{tag} 1000 ohm",
                quantityInStock = 1,
                vendors = new[] { new { vendorName = "TME", sku = $"SKU-{tag}" } },
            }
        );

        Assert.Equal(2, (await SearchAsync(tag.ToUpperInvariant())).Count);
        Assert.Equal($"{tag} 100% cotton", Assert.Single(await SearchAsync($"{tag} 100%")).Name);
        Assert.Equal($"{tag} 1000 ohm", Assert.Single(await SearchAsync($"sku-{tag}")).Name);
        Assert.Empty(await SearchAsync($"{tag}\\"));
    }

    [Fact]
    public async Task Search_gives_one_page_at_a_time()
    {
        var tag = Guid.NewGuid().ToString("N");
        // The same name on every part, so that only the id decides the order.
        for (var i = 0; i < 5; i++)
            await CreateAsync(
                new
                {
                    name = tag,
                    quantityInStock = 1,
                    vendors = new[] { new { vendorName = "Mouser" }, new { vendorName = "TME" } },
                }
            );
        var all = (await SearchAsync(tag)).Select(p => p.Id).ToList();

        var pages = new List<PartsPageDto>();
        foreach (var page in new[] { 1, 2, 3, 99, 0 })
            pages.Add(
                (
                    await _client.GetFromJsonAsync<PartsPageDto>(
                        $"/api/parts?search={tag}&page={page}&pageSize=2",
                        Cancel
                    )
                )!
            );

        Assert.Equal(all, pages.Take(3).SelectMany(p => p.Items).Select(p => p.Id));
        Assert.Equal([1, 2, 3, 3, 1], pages.Select(p => p.Page));
        Assert.All(pages, p => Assert.Equal(5, p.Total));
        Assert.All(pages.SelectMany(p => p.Items), p => Assert.Equal(2, p.Vendors.Count));
    }

    [Theory]
    [InlineData("""{"quantityInStock":1}""", "Enter a name.")]
    [InlineData("""{"name":"   ","quantityInStock":1}""", "Enter a name.")]
    [InlineData("""{"name":"X"}""", "Enter the quantity in stock.")]
    [InlineData(
        """{"name":"X","quantityInStock":-1}""",
        "The quantity in stock can't be negative."
    )]
    [InlineData(
        """{"name":"X","quantityInStock":1,"vendors":[{"sku":"1"}]}""",
        "Enter the vendor's name."
    )]
    [InlineData(
        """{"name":"X","quantityInStock":1,"vendors":[{"vendorName":"A","url":"javascript:alert(1)"}]}""",
        "The link must start with http:// or https://."
    )]
    [InlineData(
        """{"name":"X","quantityInStock":1,"vendors":[{"vendorName":"A","unitPrice":1}]}""",
        "Enter a currency for the price."
    )]
    [InlineData(
        """{"name":"X","quantityInStock":1,"vendors":[{"vendorName":"A"},{"vendorName":"a"}]}""",
        "A is listed twice. Give each entry a different SKU, or remove one."
    )]
    [InlineData(
        """{"name":"X","quantityInStock":1,"vendors":[null]}""",
        "Enter the vendor's name."
    )]
    public async Task Rejects_invalid_parts_with_a_readable_message(
        string body,
        string expectedMessage
    )
    {
        var response = await _client.PostAsync(
            "/api/parts",
            new StringContent(body, null, "application/json"),
            Cancel
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var messages = problem
            .GetProperty("errors")
            .EnumerateObject()
            .SelectMany(e => e.Value.EnumerateArray().Select(m => m.GetString()));
        Assert.Contains(expectedMessage, messages);
    }

    [Fact]
    public async Task A_rejected_update_leaves_the_part_as_it_was()
    {
        var created = await CreateAsync(
            new
            {
                name = Unique("Fuse"),
                quantityInStock = 5,
                vendors = new[] { new { vendorName = "TME" } },
            }
        );

        var response = await _client.PutAsJsonAsync(
            $"/api/parts/{created.Id}",
            new
            {
                name = "Changed",
                quantityInStock = 1,
                vendors = new[] { new { vendorName = "TME", url = "ftp://x" } },
            },
            Cancel
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var part = await _client.GetFromJsonAsync<PartDto>($"/api/parts/{created.Id}", Cancel);
        Assert.Equal(created.Name, part!.Name);
        Assert.Equal(5, part.QuantityInStock);
        Assert.Single(part.Vendors);
    }

    [Fact]
    public async Task Answers_404_for_an_unknown_part()
    {
        var url = $"/api/parts/{Guid.NewGuid()}";

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(url, Cancel)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await _client.PutAsJsonAsync(url, new { name = "X", quantityInStock = 1 }, Cancel)
            ).StatusCode
        );
    }

    private async Task<PartDto> CreateAsync(object body)
    {
        var response = await _client.PostAsJsonAsync("/api/parts", body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PartDto>(Cancel))!;
    }

    private async Task<List<PartDto>> SearchAsync(string search) =>
        (
            await _client.GetFromJsonAsync<PartsPageDto>(
                $"/api/parts?search={Uri.EscapeDataString(search)}",
                Cancel
            )
        )!.Items;
}
