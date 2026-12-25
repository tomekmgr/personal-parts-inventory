using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Locations;
using Ppi.Application.Parts;

namespace Ppi.Api.Tests;

public sealed class LocationsApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    // Tests share a database, so each one uses a location nobody else has.
    private readonly string _box = $"Półka {Guid.NewGuid():N}/";

    [Fact]
    public async Task Lists_locations_by_number_and_ignores_case()
    {
        await CreateAsync("A", $"{_box}10");
        await CreateAsync("B", $"{_box}9");
        await CreateAsync("C", $"{_box}9");
        await CreateAsync("D", $"{_box}9".ToUpperInvariant());

        var locations = await _client.GetFromJsonAsync<List<LocationDto>>("/api/locations", Cancel);
        Assert.Equal(
            [new($"{_box}9", 3), new($"{_box}10", 1)],
            locations!.Where(l => l.Name.StartsWith(_box, StringComparison.OrdinalIgnoreCase))
        );

        var contents = await GetAsync($" {_box}9 ".ToUpperInvariant());
        Assert.Equal($"{_box}9", contents.Name);
        Assert.Equal(["B", "C", "D"], contents.Parts.Select(p => p.Name));
    }

    [Fact]
    public async Task Shows_an_empty_location()
    {
        var contents = await GetAsync(_box);

        Assert.Equal(_box, contents.Name);
        Assert.Empty(contents.Parts);
    }

    [Fact]
    public async Task Saves_every_count_or_none()
    {
        var first = await CreateAsync("A", _box);
        var second = await CreateAsync("B", _box);

        var refused = await CountAsync(new(first.Id, 3), new(second.Id, -1));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("B: ", await refused.Content.ReadAsStringAsync(Cancel));
        var unknown = await CountAsync(new(first.Id, 3), new(Guid.NewGuid(), 1));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal([10, 10], (await GetAsync(_box)).Parts.Select(p => p.QuantityInStock));

        (await CountAsync(new(first.Id, 3), new(second.Id, 0))).EnsureSuccessStatusCode();
        Assert.Equal([3, 0], (await GetAsync(_box)).Parts.Select(p => p.QuantityInStock));
    }

    private Task<HttpResponseMessage> CountAsync(params PartCountInput[] counts) =>
        _client.PutAsJsonAsync("/api/parts/counts", new CountPartsCommand(counts), Cancel);

    private async Task<LocationContentsDto> GetAsync(string name) =>
        (
            await _client.GetFromJsonAsync<LocationContentsDto>(
                $"/api/locations/contents?name={Uri.EscapeDataString(name)}",
                Cancel
            )
        )!;

    private async Task<PartDto> CreateAsync(string name, string location)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/parts",
            new
            {
                name,
                location,
                quantityInStock = 10,
            },
            Cancel
        );
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PartDto>(Cancel))!;
    }
}
