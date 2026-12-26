using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ppi.Application.Import;
using Ppi.Application.Parts;
using Ppi.Domain;

namespace Ppi.Infrastructure.Tme;

/// <summary>Finds parts in the catalog of TME (Transfer Multisort Elektronik), with its API v2.</summary>
internal sealed class TmePartSource(HttpClient http, PpiDbContext db, ILogger<TmePartSource> logger)
    : IPartSource
{
    public string Vendor => "TME";

    private const int BatchSize = 50;

    // What TME calls the package: "0603" for chip parts, "SO8" for others. The first one present is used.
    private static readonly string[] PackageParameters = ["Case - inch", "Case"];

    // TME allows 2 requests a second for prices, and 10 for everything else.
    private static readonly TimeSpan PriceInterval = TimeSpan.FromMilliseconds(550);

    // A price is only a suggestion while the user scans a bag, so don't keep them waiting for it.
    private static readonly TimeSpan PriceTimeout = TimeSpan.FromSeconds(4);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<ErrorOr<IReadOnlyList<SourcePart>>> FindAsync(
        IReadOnlyList<string> numbers,
        CancellationToken ct
    )
    {
        return await AskAsync<IReadOnlyList<SourcePart>>(
            async token =>
            {
                var found = await FindProductsAsync("mpns[]", numbers, token);
                var foundNumbers = found.Select(f => f.Number).ToHashSet();
                var rest = numbers.Where(n => !foundNumbers.Contains(n)).ToList();
                found.AddRange(await FindProductsAsync("symbols[]", rest, token));

                var symbols = found.Select(f => f.Product.Symbol).Distinct().ToList();
                var packages = await GetPackagesAsync(symbols, token);
                var prices = await GetPricesAsync(symbols, token);
                return found.ConvertAll(f =>
                {
                    var offer = prices.GetValueOrDefault(f.Product.Symbol);
                    var part = ToPart(
                        f.Product,
                        packages.GetValueOrDefault(f.Product.Symbol),
                        offer
                    );
                    return new SourcePart(f.Number, part, offer);
                });
            },
            Timeout.InfiniteTimeSpan,
            ct
        );
    }

    public Task<ErrorOr<SourcePrices?>> FindPricesAsync(string symbol, CancellationToken ct) =>
        AskAsync(
            async token => (await GetPricesAsync([symbol], token)).Values.FirstOrDefault(),
            PriceTimeout,
            ct
        );

    public Task<ErrorOr<IReadOnlyDictionary<string, SourcePrices>>> FindPricesAsync(
        IReadOnlyList<string> symbols,
        CancellationToken ct
    ) =>
        AskAsync<IReadOnlyDictionary<string, SourcePrices>>(
            async token =>
            {
                // Users can enter symbols too, so only ask for prices of those that TME knows.
                var found = await FindProductsAsync("symbols[]", symbols, token);
                var known = found.Select(f => f.Product.Symbol).Distinct().ToList();
                var prices = await GetPricesAsync(known, token);
                return prices.ToDictionary(p => p.Key.ToUpperInvariant(), p => p.Value);
            },
            Timeout.InfiniteTimeSpan,
            ct
        );

    /// <summary>Signs in and asks TME something, or says why that didn't work.</summary>
    private async Task<ErrorOr<T>> AskAsync<T>(
        Func<CancellationToken, Task<T>> ask,
        TimeSpan timeout,
        CancellationToken ct
    )
    {
        var key = await db.ApiKeys.AsNoTracking().FirstOrDefaultAsync(k => k.Service == Vendor, ct);
        if (key is null)
        {
            return ImportErrors.KeyMissing(Vendor);
        }

        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(timeout);
        try
        {
            if (await SignInAsync(key, limited.Token) is not { } accessToken)
            {
                return ImportErrors.KeyRejected(Vendor);
            }

            http.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);
            return await ask(limited.Token);
        }
        catch (HttpRequestException error)
        {
            logger.LogWarning(error, "TME request failed with status {Status}", error.StatusCode);
            return error.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ImportErrors.KeyRejected(
                    Vendor
                ),
                HttpStatusCode.TooManyRequests => ImportErrors.Busy(Vendor),
                _ => ImportErrors.Unavailable(Vendor),
            };
        }
        catch (JsonException error)
        {
            logger.LogWarning(error, "TME sent an answer that the app can't read");
            return ImportErrors.Unavailable(Vendor);
        }
        catch (OperationCanceledException error) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(error, "TME took too long to answer");
            return ImportErrors.Unavailable(Vendor);
        }
    }

    public IReadOnlyList<string> ReadLink(string? link)
    {
        if (
            !Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri)
            || !(uri.Host == "tme.eu" || uri.Host.EndsWith(".tme.eu", StringComparison.Ordinal))
        )
        {
            return [];
        }

        // Such as /pl/details/24aa02e48t-i_ot/pamieci-eeprom-szeregowe/microchip-technology/.
        var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var details = Array.IndexOf(path, "details");
        if (details < 0 || details + 1 >= path.Length)
        {
            return [];
        }

        var symbol = Uri.UnescapeDataString(path[details + 1]).ToUpperInvariant();
        // An underscore usually stands for a slash, but it can also be part of the symbol.
        return symbol.Contains('_') ? [symbol.Replace('_', '/'), symbol] : [symbol];
    }

    /// <summary>Gets an access token, or null if TME doesn't accept the key.</summary>
    private async Task<string?> SignInAsync(ApiKey key, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/token")
        {
            Headers =
            {
                Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes($"{key.Token}:{key.Secret}"))
                ),
            },
            Content = new FormUrlEncodedContent([new("grant_type", "client_credentials")]),
        };
        try
        {
            return (await SendAsync<TmeAccessToken>(request, ct)).AccessToken;
        }
        catch (HttpRequestException error) when (error.StatusCode is HttpStatusCode.BadRequest)
        {
            // TME answers 400 with "E_TOKEN_NOT_FOUND" for a wrong token.
            return null;
        }
    }

    private async Task<List<(string Number, TmeProduct Product)>> FindProductsAsync(
        string parameter,
        IReadOnlyList<string> numbers,
        CancellationToken ct
    )
    {
        List<(string, TmeProduct)> found = [];
        foreach (var batch in numbers.Chunk(BatchSize))
        {
            var products = await GetAsync<TmeProduct>("/products", parameter, batch, ct);
            var byNumber = batch.ToLookup(PartNumbers.Simplify);
            foreach (var product in products)
            {
                // TME doesn't say which number a product answers, so compare them.
                var answers = (product.ManufacturerSymbols ?? [])
                    .Append(product.Symbol)
                    .Select(PartNumbers.Simplify)
                    .Distinct()
                    .SelectMany(number => byNumber[number]);
                found.AddRange(answers.Select(number => (number, product)));
            }
        }

        return found;
    }

    private async Task<Dictionary<string, string>> GetPackagesAsync(
        IReadOnlyList<string> symbols,
        CancellationToken ct
    )
    {
        Dictionary<string, string> packages = [];
        foreach (var batch in symbols.Chunk(BatchSize))
        {
            var specifications = await GetAsync<TmeSpecification>(
                "/products/parameters",
                "symbols[]",
                batch,
                ct
            );
            foreach (var specification in specifications)
            {
                var parameters = specification.Parameters?.Elements ?? [];
                var package = PackageParameters
                    .SelectMany(name => parameters.Where(p => p.Name == name))
                    .Select(p => p.Values?.FirstOrDefault()?.Value)
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                if (package is not null)
                {
                    packages[specification.Symbol] = package;
                }
            }
        }

        return packages;
    }

    /// <summary>
    /// Gets prices with or without VAT, as the user chose. Symbols without a usable price are left out.
    /// </summary>
    private async Task<Dictionary<string, SourcePrices>> GetPricesAsync(
        IReadOnlyList<string> symbols,
        CancellationToken ct
    )
    {
        var settings =
            await db.PriceSettings.AsNoTracking().FirstOrDefaultAsync(ct)
            ?? PriceSettings.CreateDefault();
        Dictionary<string, SourcePrices> prices = [];
        foreach (var (index, batch) in symbols.Chunk(BatchSize).Index())
        {
            if (index > 0)
            {
                await Task.Delay(PriceInterval, ct);
            }

            var offers = await GetAsync<TmeOffer>(
                "/products/data?scope[]=prices",
                "symbols[]",
                batch,
                ct
            );
            foreach (var offer in offers)
            {
                if (ToPrices(offer.Prices, settings) is { } converted)
                {
                    prices[offer.Symbol] = converted;
                }
            }
        }

        return prices;
    }

    private async Task<IReadOnlyList<T>> GetAsync<T>(
        string path,
        string parameter,
        IEnumerable<string> values,
        CancellationToken ct
    )
    {
        var query = string.Join('&', values.Select(v => $"{parameter}={Uri.EscapeDataString(v)}"));
        var separator = path.Contains('?') ? '&' : '?';
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{path}{separator}{query}")
        {
            Headers = { AcceptLanguage = { new("en") } },
        };
        return (await SendAsync<TmeResponse<T>>(request, ct)).Data.Elements;
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new JsonException("The answer is empty.");
    }

    private static SourcePrices? ToPrices(TmePrices? prices, PriceSettings settings)
    {
        if (prices is not { Currency: { } currency, Elements: { } elements })
        {
            return null;
        }

        // If TME ever leaves the type out, the price is taken as it is.
        var includesVat = prices.Type switch
        {
            "GROSS" => true,
            "NET" => false,
            _ => settings.IncludeVat,
        };
        var rate = ReadRate(prices.Tax);
        List<PriceBreak> breaks = [];
        foreach (var element in elements)
        {
            if (settings.Convert(element.Price, includesVat, rate) is { } price)
            {
                breaks.Add(new(element.Amount, price));
            }
        }

        return breaks.Count > 0 ? new(currency, breaks) : null;
    }

    /// <summary>Null if there is no rate that the app can read, so that the prices can still be used.</summary>
    private static decimal? ReadRate(TmeTax? tax) =>
        decimal.TryParse(
            tax?.Rate.ToString(),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var rate
        ) && rate is >= 0 and <= 100
            ? rate
            : null;

    private PartInput ToPart(TmeProduct product, string? package, SourcePrices? prices)
    {
        // The price for the smallest amount that TME sells.
        var price = prices?.For(1);
        return new PartInput
        {
            Name = Shorten(product.Description, PartLimits.Name) ?? product.Symbol,
            ManufacturerPartNumber =
                Shorten(product.ManufacturerSymbols?.FirstOrDefault(), PartLimits.ShortText)
                ?? product.Symbol,
            Manufacturer = Shorten(product.Manufacturer?.Name, PartLimits.ShortText),
            Category = Shorten(product.Category?.Name, PartLimits.ShortText),
            Package = Shorten(package, PartLimits.ShortText),
            Vendors =
            [
                new PartVendorInput
                {
                    VendorName = Vendor,
                    Sku = product.Symbol,
                    Url = PageOf(product.Symbol),
                    UnitPrice = price,
                    Currency = price is null ? null : prices!.Currency,
                },
            ],
        };
    }

    /// <summary>The product's page. TME writes "24AA02E48T-I/OT" as "24aa02e48t-i_ot" there.</summary>
    private static string PageOf(string symbol) =>
        $"https://www.tme.eu/en/details/{Uri.EscapeDataString(symbol.ToLowerInvariant().Replace('/', '_'))}/";

    private static string? Shorten(string? text, int maxLength) =>
        string.IsNullOrWhiteSpace(text) ? null
        : text.Length <= maxLength ? text
        : text[..maxLength];
}
