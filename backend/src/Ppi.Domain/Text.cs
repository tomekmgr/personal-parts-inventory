using ErrorOr;

namespace Ppi.Domain;

internal static class Text
{
    /// <summary>Trims the text, and turns blank text into null.</summary>
    public static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static void CheckLength(
        List<Error> errors,
        string? value,
        int maxLength,
        string code,
        string label
    )
    {
        if (value?.Length > maxLength)
        {
            errors.Add(
                Error.Validation(
                    $"{code}TooLong",
                    $"The {label} can have at most {maxLength} characters."
                )
            );
        }
    }
}
