using Ppi.Application.Abstractions;
using Ppi.Domain;

namespace Ppi.Application.Settings;

/// <summary>Says whether there is a TME key. Never holds the key itself, so it can't leak from here.</summary>
/// <param name="TokenEnd">The last characters of the token, so that the user can tell which key it is.</param>
public sealed record TmeKeyDto(bool IsSet, string? TokenEnd, DateTimeOffset? UpdatedAt)
{
    private const int ShownCharacters = 4;

    public static TmeKeyDto From(ApiKey? key) =>
        key is null
            ? new(false, null, null)
            : new(
                true,
                key.Token.Length > ShownCharacters * 2 ? key.Token[^ShownCharacters..] : null,
                key.UpdatedAt
            );
}

public sealed record GetTmeKeyQuery : IQuery<TmeKeyDto>;
