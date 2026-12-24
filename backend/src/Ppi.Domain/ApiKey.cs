using ErrorOr;

namespace Ppi.Domain;

/// <summary>The user's own key for an online service that the app fetches data from.</summary>
public sealed class ApiKey
{
    public const int MaxLength = 200;

    // For EF Core.
    private ApiKey() { }

    /// <summary>The service's name, such as <see cref="Tme"/>. There is one key per service.</summary>
    public string Service { get; private set; } = null!;
    public string Token { get; private set; } = null!;
    public string Secret { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }

    public const string Tme = "TME";

    /// <summary>Creates a key, or returns every rule that the values break.</summary>
    public static ErrorOr<ApiKey> Create(
        string service,
        string? token,
        string? secret,
        DateTimeOffset now
    )
    {
        var key = new ApiKey { Service = service };
        var updated = key.Update(token, secret, now);
        return updated.IsError ? updated.Errors : key;
    }

    /// <summary>Replaces the key, or changes nothing and returns every rule that the values break.</summary>
    public ErrorOr<Updated> Update(string? token, string? secret, DateTimeOffset now)
    {
        var cleanToken = Text.Clean(token);
        var cleanSecret = Text.Clean(secret);

        List<Error> errors = [];
        if (cleanToken is null)
        {
            errors.Add(ApiKeyErrors.TokenRequired);
        }

        if (cleanSecret is null)
        {
            errors.Add(ApiKeyErrors.SecretRequired);
        }

        Text.CheckLength(errors, cleanToken, MaxLength, "ApiKey.Token", "token");
        Text.CheckLength(errors, cleanSecret, MaxLength, "ApiKey.Secret", "secret");
        if (errors.Count > 0)
        {
            return errors;
        }

        Token = cleanToken!;
        Secret = cleanSecret!;
        UpdatedAt = now;
        return Result.Updated;
    }
}
