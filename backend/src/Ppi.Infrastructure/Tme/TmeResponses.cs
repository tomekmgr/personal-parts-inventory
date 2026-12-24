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

internal sealed record TmePrices(IReadOnlyList<TmePrice>? Elements, string? Currency);

internal sealed record TmePrice(decimal Amount, decimal Price);

internal sealed record TmeSpecification(string Symbol, TmeElements<TmeParameter>? Parameters);

internal sealed record TmeParameter(string Name, IReadOnlyList<TmeParameterValue>? Values);

internal sealed record TmeParameterValue(string? Value);
