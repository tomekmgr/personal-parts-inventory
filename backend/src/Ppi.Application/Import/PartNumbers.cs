namespace Ppi.Application.Import;

public static class PartNumbers
{
    /// <summary>
    /// Leaves out what vendors write in different ways, such as the slash in "LM358D/NOPB".
    /// Keeps the decimal point, because "R0603-4.7" and "R0603-47" are different parts.
    /// A comma counts as a point, because TME writes "BC847B,215" as "BC847B.215".
    /// </summary>
    public static string Simplify(string number) =>
        string.Concat(number.Replace(',', '.').Where(c => char.IsLetterOrDigit(c) || c == '.'))
            .ToUpperInvariant();
}
