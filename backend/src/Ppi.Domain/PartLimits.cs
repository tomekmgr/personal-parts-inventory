namespace Ppi.Domain;

/// <summary>Limits shared by the domain rules and the database columns.</summary>
public static class PartLimits
{
    public const int Name = 200;
    public const int ShortText = 100;
    public const int Unit = 20;
    public const int PackSize = 1_000_000;
    public const int Url = 2000;
    public const int Notes = 4000;
    public const decimal UnitPrice = 999_999_999;
}
