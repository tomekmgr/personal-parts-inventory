using System.Text.Json;

namespace Ppi.Infrastructure.Tme;

// The parts of the TME API v2 answers that the app uses. See https://developers.tme.eu/openapi.json.

internal sealed record TmeAccessToken(string AccessToken);

internal sealed record TmeResponse<T>(TmeElements<T> Data);

internal sealed record TmeElements<T>(IReadOnlyList<T> Elements);

internal sealed record TmeProduct(
    string Symbol,
    string? Description,
    IReadOnlyList<string>? ManufacturerSymbols,
    TmeName? Manufacturer,
    TmeName? Category
);

internal sealed record TmeName(string? Name);

internal sealed record TmeOffer(string Symbol, TmePrices? Prices);

/// <param name="Type">Whether the prices are "NET" or "GROSS". TME decides that, not the request.</param>
internal sealed record TmePrices(
    IReadOnlyList<TmePrice>? Elements,
    string? Currency,
    string? Type,
    TmeTax? Tax
);

/// <param name="Rate">The percentage. TME documents it as text, but its example is a number.</param>
internal sealed record TmeTax(JsonElement Rate);

internal sealed record TmePrice(decimal Amount, decimal Price);

internal sealed record TmeSpecification(string Symbol, TmeElements<TmeParameter>? Parameters);

internal sealed record TmeParameter(string Name, IReadOnlyList<TmeParameterValue>? Values);

internal sealed record TmeParameterValue(string? Value);
