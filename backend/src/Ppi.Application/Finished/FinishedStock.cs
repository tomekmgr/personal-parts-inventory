using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Finished;

/// <summary>Keeps the stock of finished boards up to date while a run changes.</summary>
public sealed class FinishedStock(IFinishedBoardRepository boards, TimeProvider clock)
{
    /// <summary>
    /// Adds the boards that a change finished, and removes those that it reopened.
    /// A reopened board that left the stock already stays as it is.
    /// </summary>
    /// <param name="finishedBefore">What <see cref="AssemblyRun.FinishedBoards"/> returned before the change.</param>
    public async Task UpdateAsync(
        AssemblyRun run,
        IReadOnlyList<int> finishedBefore,
        CancellationToken ct
    )
    {
        var finished = run.FinishedBoards();
        var added = finished.Except(finishedBefore).ToList();
        var reopened = finishedBefore.Except(finished).ToHashSet();
        if (added.Count == 0 && reopened.Count == 0)
        {
            return;
        }

        var known = await boards.FindByRunAsync(run.Id, ct);
        foreach (
            var board in known.Where(b => b.IsInStock && reopened.Contains(b.BoardNumber!.Value))
        )
        {
            boards.Remove(board);
        }

        Add(run, added.Except(known.Select(b => b.BoardNumber!.Value)));
    }

    /// <summary>Adds the finished boards of a run that aren't in stock and never were.</summary>
    public async Task AddMissingAsync(AssemblyRun run, CancellationToken ct)
    {
        var known = await boards.FindByRunAsync(run.Id, ct);
        Add(run, run.FinishedBoards().Except(known.Select(b => b.BoardNumber!.Value)));
    }

    private void Add(AssemblyRun run, IEnumerable<int> numbers)
    {
        foreach (var number in numbers)
        {
            var board = FinishedBoard.CreateFromRun(run, number, clock.GetUtcNow());
            if (!board.IsError)
            {
                boards.Add(board.Value);
            }
        }
    }
}
