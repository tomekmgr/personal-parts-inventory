using ErrorOr;

namespace Ppi.Domain;

public static class ApiKeyErrors
{
    public static Error TokenRequired { get; } =
        Error.Validation("ApiKey.TokenRequired", "Enter the token.");

    public static Error SecretRequired { get; } =
        Error.Validation("ApiKey.SecretRequired", "Enter the application secret.");
}
