namespace Ppi.Domain;

/// <summary>Limits shared by the domain rules and the database columns.</summary>
public static class AssemblyLimits
{
    public const int Boards = 200;
    public const int Steps = 1000;

    /// <summary>In characters. A small board takes about 50,000.</summary>
    public const int Drawing = 10_000_000;
}
