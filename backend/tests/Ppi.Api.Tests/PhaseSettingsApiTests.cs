using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Settings;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class PhaseSettingsApiTests(ApiFixture api)
{
    private const string Url = "/api/settings/phases";

    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Saves_the_phases_in_their_order()
    {
        Assert.Equal(["Top side", "Test", "Bottom side"], await NamesAsync());

        await SaveAsync(new("Bottom", PhaseKind.Bottom), new("Top", PhaseKind.Top));
        Assert.Equal(["Bottom", "Top"], await NamesAsync());

        await SaveAsync(
            new("Top", PhaseKind.Top),
            new("Pack", PhaseKind.Other),
            new("Bottom", PhaseKind.Bottom)
        );
        Assert.Equal(["Top", "Pack", "Bottom"], await NamesAsync());
        Assert.Contains("\"kind\":\"Other\"", await _client.GetStringAsync(Url, Cancel));

        var refused = await _client.PutAsJsonAsync(
            Url,
            new SavePhaseSettingsCommand([new("Test", PhaseKind.Test)]),
            Cancel
        );
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var none = await _client.PutAsJsonAsync(Url, new SavePhaseSettingsCommand(null), Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal(["Top", "Pack", "Bottom"], await NamesAsync());
    }

    private async Task SaveAsync(params Application.Assembly.AssemblyPhaseInput[] phases) =>
        (
            await _client.PutAsJsonAsync(Url, new SavePhaseSettingsCommand(phases), Cancel)
        ).EnsureSuccessStatusCode();

    private async Task<IEnumerable<string>> NamesAsync() =>
        (await _client.GetFromJsonAsync<PhaseSettingsDto>(Url, Cancel))!.Phases.Select(p => p.Name);
}
