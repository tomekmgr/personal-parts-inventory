using ErrorOr;
using Microsoft.AspNetCore.Mvc;

namespace Ppi.Api;

public static class ErrorExtensions
{
    public static ActionResult ToProblem(this List<Error> errors)
    {
        if (errors.Count == 0)
            return new ObjectResult(new ProblemDetails { Status = 500 }) { StatusCode = 500 };

        var status = errors[0].Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status500InternalServerError,
        };

        var details = new ValidationProblemDetails(
            errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray())
        )
        {
            Status = status,
            // The SPA shows Title to the user: use the domain message when there is exactly one.
            Title = status switch
            {
                StatusCodes.Status500InternalServerError => "An unexpected error occurred.",
                _ when errors.Count == 1 => errors[0].Description,
                _ => "One or more errors occurred.",
            },
        };

        return new ObjectResult(details) { StatusCode = status };
    }
}
