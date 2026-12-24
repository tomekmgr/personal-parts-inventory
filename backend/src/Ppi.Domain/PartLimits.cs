namespace Ppi.Domain;

/// <summary>Text lengths used by both the validation and the database columns.</summary>
public static class PartLimits
{
    public const int Name = 200;
    public const int ShortText = 100;
    public const int Url = 2000;
    public const int Notes = 4000;
}
