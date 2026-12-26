using ErrorOr;

namespace Ppi.Domain;

/// <summary>The day on which money was spent.</summary>
internal static class SpendingDate
{
    private const int FirstYear = 2000;

    /// <summary>Tomorrow is allowed, because the user can be in a time zone that is ahead.</summary>
    public static void Check(List<Error> errors, DateOnly? date, DateTimeOffset now)
    {
        if (date is null)
        {
            errors.Add(SpendingErrors.DateRequired);
        }
        else if (date.Value.Year < FirstYear || date > Today(now).AddDays(1))
        {
            errors.Add(SpendingErrors.DateOutOfRange);
        }
    }

    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);
}
