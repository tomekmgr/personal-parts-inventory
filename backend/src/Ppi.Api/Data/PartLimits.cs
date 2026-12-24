namespace Ppi.Api.Data;

/// <summary>Text lengths used by both the database columns and the request validation.</summary>
public static class PartLimits
{
    public const int Name = 200;
    public const int ShortText = 100;
    public const int Url = 2000;
    public const int Notes = 4000;
}
