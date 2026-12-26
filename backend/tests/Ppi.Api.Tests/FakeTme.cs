using System.Net;
using System.Web;

namespace Ppi.Api.Tests;

/// <summary>Answers like the TME API v2, with one product per known number.</summary>
public sealed class FakeTme : HttpMessageHandler
{
    public const string Token = "test-token";
    public const string Secret = "test-secret";

    private const string Capacitor = """
        {
          "symbol": "CL10A105KA8NNNC",
          "description": "Capacitor: ceramic; MLCC; 1uF; 25V; X5R; ±10%; SMD; 0603",
          "manufacturer_symbols": ["CL10A105KA8NNNC"],
          "manufacturer": { "id": 1, "name": "SAMSUNG" },
          "category": { "id": 2, "name": "MLCC SMD capacitors" },
          "minimal_amount": 100
        }
        """;

    public const string GrossPrices =
        "\"type\": \"GROSS\", \"tax\": { \"type\": \"VAT\", \"rate\": 23 }";

    /// <summary>What the answers say about VAT. The prices themselves are always the same.</summary>
    public string Vat { get; set; } = GrossPrices;

    /// <summary>Set to make every catalog request fail with this status.</summary>
    public HttpStatusCode? Failure { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var url = request.RequestUri!;
        if (url.AbsolutePath == "/auth/token")
        {
            var key = Convert.ToBase64String(
                System.Text.Encoding.UTF8.GetBytes($"{Token}:{Secret}")
            );
            var form = await request.Content!.ReadAsStringAsync(cancellationToken);
            return
                request.Headers.Authorization?.ToString() == $"Basic {key}"
                && form == "grant_type=client_credentials"
                ? Json("""{"access_token":"abc","token_type":"Bearer","expires_in":300}""")
                : new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        if (request.Headers.Authorization?.ToString() != "Bearer abc")
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        if (Failure is { } status)
        {
            return new HttpResponseMessage(status);
        }

        var query = HttpUtility.ParseQueryString(url.Query);
        var symbols = query.GetValues("symbols[]") ?? [];
        var numbers = query.GetValues("mpns[]") ?? [];
        if (symbols.Length > 50 || numbers.Length > 50)
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        return url.AbsolutePath switch
        {
            "/products" => Elements([
                .. numbers
                    .Where(n => n.StartsWith("CL10A", StringComparison.OrdinalIgnoreCase))
                    .Select(_ => Capacitor),
                .. numbers
                    .Where(n => n.StartsWith("GEN-") && !n.EndsWith("-TME"))
                    .Select(n => Generated(n, n + "-TME")),
                // Symbols have slashes. The underscore is only how links write them.
                .. symbols
                    .Where(s => s.EndsWith("-TME") && !s.Contains('_'))
                    .Select(s => Generated(s[..^4], s)),
            ]),
            "/products/parameters" => Elements(
                symbols
                    .Where(s => s.StartsWith("CL10A"))
                    .Select(s =>
                        $$"""
                            {
                              "symbol": "{{s}}",
                              "parameters": { "elements": [
                                { "id": 1, "name": "Case - mm", "values": [{ "id": 1, "value": "1608" }] },
                                { "id": 2, "name": "Case - inch", "values": [{ "id": 2, "value": "0603" }] }
                              ] }
                            }
                            """
                    )
            ),
            "/products/data" => Elements(
                symbols.Select(s =>
                    $$"""
                        {
                          "symbol": "{{s}}",
                          "prices": {
                            "currency": "EUR",
                            {{Vat}},
                            "elements": [{ "amount": 1000, "price": 0.0071 }, { "amount": 100, "price": 0.0123 }]
                          }
                        }
                        """
                )
            ),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private static string Generated(string number, string symbol) =>
        $$"""{ "symbol": "{{symbol}}", "description": "Part {{number}}", "manufacturer_symbols": ["{{number}}"] }""";

    private static HttpResponseMessage Elements(IEnumerable<string> elements) =>
        Json($$"""{"status":"OK","data":{"elements":[{{string.Join(',', elements)}}] } }""");

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        };
}
