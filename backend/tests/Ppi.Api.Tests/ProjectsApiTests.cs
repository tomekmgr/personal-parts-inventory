using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ppi.Application.Parts;
using Ppi.Application.Projects;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class ProjectsApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    // Tests share a database, so each one uses names nobody else has.
    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    [Fact]
    public async Task Creates_a_project_with_known_new_and_missing_parts()
    {
        var known = await AddPartAsync(Unique("KNOWN"), 12);
        var number = Unique("NEW");
        var newPart = new PartInput
        {
            Name = "New part",
            ManufacturerPartNumber = number,
            Vendors = [new PartVendorInput { VendorName = Unique("Shop") }],
        };

        var project = await CreateAsync([
            new()
            {
                References = "C1,C2",
                Quantity = 2,
                PartId = known.Id,
            },
            new()
            {
                References = "R1",
                Quantity = 1,
                NewPart = newPart,
            },
            // The same new part again, which must not be added twice.
            new()
            {
                References = "R2",
                Quantity = 3,
                NewPart = newPart with { ManufacturerPartNumber = number.ToLowerInvariant() },
            },
            new()
            {
                References = "J1",
                Value = "Conn_01x06",
                Quantity = 1,
            },
        ]);

        var read = await _client.GetFromJsonAsync<ProjectDto>(
            $"/api/projects/{project.Id}",
            Cancel
        );
        Assert.Equal(["C1,C2", "R1", "R2", "J1"], read!.Lines.Select(l => l.References));
        Assert.Equal([2, 1, 3, 1], read.Lines.Select(l => l.Quantity));
        Assert.Equal(12, read.Lines[0].Part!.QuantityInStock);
        Assert.Equal(0, read.Lines[1].Part!.QuantityInStock);
        Assert.Equal(read.Lines[1].Part!.Id, read.Lines[2].Part!.Id);
        Assert.Null(read.Lines[3].Part);
        Assert.Single(await SearchPartsAsync(number));

        var all = await _client.GetFromJsonAsync<List<ProjectSummaryDto>>("/api/projects", Cancel);
        var summary = all!.Single(p => p.Id == project.Id);
        // R1 and R2 are the same part.
        Assert.Equal((3, 1, 7), (summary.Parts, summary.LinesWithoutPart, summary.PiecesPerBoard));
        Assert.Null(summary.SellPrice);
    }

    [Fact]
    public async Task Uses_the_part_that_was_added_in_the_meantime()
    {
        var known = await AddPartAsync(Unique("KNOWN"), 12);

        var project = await CreateAsync([
            new()
            {
                Quantity = 1,
                NewPart = new()
                {
                    Name = "X",
                    ManufacturerPartNumber = known.ManufacturerPartNumber,
                },
            },
        ]);

        Assert.Equal(known.Id, Assert.Single(project.Lines).Part!.Id);
        Assert.Equal(12, project.Lines[0].Part!.QuantityInStock);
    }

    [Fact]
    public async Task Saves_nothing_when_a_line_is_wrong()
    {
        var number = Unique("NEW");

        var response = await _client.PostAsJsonAsync(
            "/api/projects",
            new ProjectInput
            {
                Name = "Wrong",
                Lines =
                [
                    new()
                    {
                        References = "R1",
                        Quantity = 1,
                        NewPart = new() { Name = "New", ManufacturerPartNumber = number },
                    },
                    new() { References = "C1", Quantity = 0 },
                    new()
                    {
                        References = "C2",
                        Quantity = 1,
                        PartId = Guid.NewGuid(),
                    },
                ],
            },
            Cancel
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            [
                "C1: The quantity per board must be between 1 and 1,000,000.",
                "C2: This part no longer exists.",
            ],
            await MessagesAsync(response)
        );
        Assert.Empty(await SearchPartsAsync(number));
    }

    [Fact]
    public async Task Updates_and_deletes_a_project_but_keeps_its_parts()
    {
        var first = await AddPartAsync(Unique("A"), 1);
        var second = await AddPartAsync(Unique("B"), 1);
        var project = await CreateAsync([
            new() { Quantity = 1, PartId = first.Id },
            new() { References = "J1", Quantity = 1 },
        ]);

        var response = await _client.PutAsJsonAsync(
            $"/api/projects/{project.Id}",
            new ProjectInput
            {
                Name = "Renamed",
                Lines =
                [
                    new()
                    {
                        References = "J1",
                        Quantity = 4,
                        PartId = second.Id,
                    },
                ],
                FixedCosts = [new("Tubing", 0.5m, "PLN"), new("Cables", 5m, "pln")],
                Phases = [new("Bottom", PhaseKind.Bottom), new("Pack", PhaseKind.Other)],
                SellPrice = 99.9m,
                SellCurrency = "PLN",
            },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await _client.GetFromJsonAsync<ProjectDto>(
            $"/api/projects/{project.Id}",
            Cancel
        );
        Assert.Equal("Renamed", updated!.Name);
        var line = Assert.Single(updated.Lines);
        Assert.Equal((second.Id, 4), (line.Part!.Id, line.Quantity));
        Assert.Equal([new("Tubing", 0.5m, "PLN"), new("Cables", 5m, "PLN")], updated.FixedCosts);
        Assert.Equal(
            [new("Bottom", PhaseKind.Bottom), new("Pack", PhaseKind.Other)],
            updated.Phases
        );
        Assert.Equal((99.9m, "PLN"), (updated.SellPrice, updated.SellCurrency));
        var listed = await _client.GetFromJsonAsync<List<ProjectSummaryDto>>(
            "/api/projects",
            Cancel
        );
        Assert.Equal(new(99.9m, "PLN"), listed!.Single(p => p.Id == updated.Id).SellPrice);

        var url = $"/api/projects/{project.Id}";
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(url, Cancel)).StatusCode);
        Assert.Single(await SearchPartsAsync(second.ManufacturerPartNumber!));
    }

    [Fact]
    public async Task Keeps_a_part_that_a_project_uses()
    {
        var part = await AddPartAsync(Unique("USED"), 1);
        var project = await CreateAsync([new() { Quantity = 1, PartId = part.Id }]);

        var refused = await _client.DeleteAsync($"/api/parts/{part.Id}", Cancel);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(
            [$"This part is used in {project.Name}. Choose another part there first."],
            await MessagesAsync(refused)
        );
        await _client.DeleteAsync($"/api/projects/{project.Id}", Cancel);
        var deleted = await _client.DeleteAsync($"/api/parts/{part.Id}", Cancel);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    private async Task<ProjectDto> CreateAsync(List<ProjectLineInput?> lines)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/projects",
            new ProjectInput { Name = Unique("Project"), Lines = lines },
            Cancel
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProjectDto>(Cancel))!;
    }

    private async Task<PartDto> AddPartAsync(string number, int quantity)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/parts",
            new PartInput
            {
                Name = $"Part {number}",
                ManufacturerPartNumber = number,
                QuantityInStock = quantity,
            },
            Cancel
        );
        return (await response.Content.ReadFromJsonAsync<PartDto>(Cancel))!;
    }

    private async Task<List<PartDto>> SearchPartsAsync(string search) =>
        (
            await _client.GetFromJsonAsync<PartsPageDto>($"/api/parts?search={search}", Cancel)
        )!.Items;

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
