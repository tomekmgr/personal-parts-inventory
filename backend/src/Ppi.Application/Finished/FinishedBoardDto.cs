using System.Text.Json.Serialization;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;

namespace Ppi.Application.Finished;

/// <summary>
/// Lists the finished boards that are in stock or left it without a sale, the oldest of each project first.
/// </summary>
public sealed record ListFinishedBoardsQuery : IQuery<List<FinishedBoardDto>>;

/// <param name="ProjectId">Null if the project was deleted.</param>
/// <param name="BoardNumber">Its number in the run that built it. Null if it was added by hand.</param>
/// <param name="Cost">What its parts and fixed costs were when it was finished.</param>
/// <param name="Left">How it left the stock. Null while it is there.</param>
public sealed record FinishedBoardDto(
    Guid Id,
    Guid? ProjectId,
    string ProjectName,
    Guid? RunId,
    int? BoardNumber,
    DateOnly FinishedOn,
    CostDto Cost,
    LeftDto? Left
)
{
    /// <param name="projectName">What the project is called now. Null if it was deleted.</param>
    public static FinishedBoardDto From(FinishedBoard board, string? projectName) =>
        new(
            board.Id,
            board.ProjectId,
            projectName ?? board.ProjectName,
            board.RunId,
            board.BoardNumber,
            board.FinishedOn,
            new(
                [
                    .. board
                        .Costs.OrderBy(c => c.Currency, StringComparer.Ordinal)
                        .Select(c => new MoneyDto(c.Amount, c.Currency)),
                ],
                board.CostIsEstimated,
                board.WithoutPrice
            ),
            board.LeftOn is { } date ? new(date, board.LeftFor!.Value, board.LeaveNote) : null
        );
}

public sealed record LeftDto(
    DateOnly Date,
    [property: JsonConverter(typeof(JsonStringEnumConverter<LeaveReason>))] LeaveReason Reason,
    string? Note
);
