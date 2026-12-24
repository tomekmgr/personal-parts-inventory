using ErrorOr;
using Microsoft.AspNetCore.Mvc;

namespace Ppi.Api.Tests;

public sealed class ErrorOrExtensionsTests
{
    [Theory]
    [InlineData(ErrorType.Validation, 400, "Details.")]
    [InlineData(ErrorType.Unauthorized, 401, "Details.")]
    [InlineData(ErrorType.Forbidden, 403, "Details.")]
    [InlineData(ErrorType.NotFound, 404, "Details.")]
    [InlineData(ErrorType.Conflict, 409, "Details.")]
    [InlineData(ErrorType.Unexpected, 500, "An unexpected error occurred.")]
    public void One_error_sets_the_status_and_title(ErrorType type, int status, string title)
    {
        var (statusCode, problem) = Convert(Error.Custom((int)type, "Part.Code", "Details."));

        Assert.Equal(status, statusCode);
        Assert.Equal(status, problem.Status);
        Assert.Equal(title, problem.Title);
    }

    [Fact]
    public void Several_errors_are_all_listed_by_code()
    {
        var (statusCode, problem) = Convert(
            Error.Validation("Part.NameRequired", "Enter a name."),
            Error.Validation("Part.QuantityNegative", "Too low.")
        );

        Assert.Equal(400, statusCode);
        Assert.Equal("One or more errors occurred.", problem.Title);
        Assert.Equal(["Enter a name."], problem.Errors["Part.NameRequired"]);
        Assert.Equal(["Too low."], problem.Errors["Part.QuantityNegative"]);
    }

    private static (int? StatusCode, ValidationProblemDetails Problem) Convert(
        params List<Error> errors
    )
    {
        var result = Assert.IsType<ObjectResult>(errors.ToProblem());
        return (result.StatusCode, Assert.IsType<ValidationProblemDetails>(result.Value));
    }
}
