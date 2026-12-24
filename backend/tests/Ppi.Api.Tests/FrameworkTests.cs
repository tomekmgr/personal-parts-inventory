using System.Net;

namespace Ppi.Api.Tests;

public sealed class FrameworkTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_check_reaches_the_database()
    {
        Assert.Equal("Healthy", await _client.GetStringAsync("/health", Cancel));
    }

    [Fact]
    public async Task Unknown_api_addresses_answer_404_with_a_json_problem()
    {
        var response = await _client.GetAsync("/api/nope", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
