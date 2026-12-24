namespace Ppi.Domain;

/// <summary>
/// Guesses which parts could replace each other. Only a suggestion: the user decides.
/// </summary>
public static class PartSimilarity
{
    // Fewer say too little: "Resistor; SMD" fits every resistor.
    private const int MinParameters = 3;

    /// <summary>
    /// Whether two descriptions such as "Capacitor: ceramic; 10uF; 16V; X5R" list the same parameters.
    /// One can list more than the other, such as a temperature range, but they can't contradict each other.
    /// </summary>
    public static bool AreAlike(
        string name,
        string? package,
        string otherName,
        string? otherPackage
    )
    {
        if (
            Text.Clean(package) is { } one
            && Text.Clean(otherPackage) is { } other
            && !one.Equals(other, StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        var parameters = ReadParameters(name);
        var otherParameters = ReadParameters(otherName);
        return Math.Min(parameters.Count, otherParameters.Count) >= MinParameters
            && (parameters.IsSubsetOf(otherParameters) || otherParameters.IsSubsetOf(parameters));
    }

    private static HashSet<string> ReadParameters(string name) =>
        name.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
