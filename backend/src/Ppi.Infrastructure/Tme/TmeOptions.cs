namespace Ppi.Infrastructure.Tme;

/// <summary>Where the TME API is. The user's key isn't here: they enter it on the Settings page.</summary>
public sealed class TmeOptions
{
    public const string Section = "Tme";

    public Uri BaseUrl { get; set; } = new("https://api.tme.eu");
}
