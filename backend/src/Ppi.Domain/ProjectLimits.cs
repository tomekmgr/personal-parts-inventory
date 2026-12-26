namespace Ppi.Domain;

/// <summary>Limits shared by the domain rules and the database columns.</summary>
public static class ProjectLimits
{
    public const int Name = 200;
    public const int Notes = 4000;
    public const int Lines = 1000;
    public const int FixedCosts = 50;
    public const int FixedCostName = 100;
    public const int References = 4000;
    public const int LineText = 300;
    public const int Quantity = 1_000_000;
    public const int PlannedQuantity = 1_000_000;
}
