using System.Runtime.CompilerServices;
using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>
/// When the rows of one query are listed. Listing each source as it answers would take the rows of
/// the slower ones off the screen and put others there a moment later, so the answers are listed in
/// one step, unless the hold ends first: then those there are, and the rest are added below. Every
/// row listed answers this query.
/// </summary>
public static class ResultSteps
{
    /// <param name="answers">One task per source, in rank order.</param>
    /// <param name="hold">Completes when what has answered should wait no longer.</param>
    /// <returns>The lists to show, in turn; the last holds every answer.</returns>
    public static async IAsyncEnumerable<IReadOnlyList<SearchResult>> ReadAsync(
        IReadOnlyList<Task<IReadOnlyList<SearchResult>>> answers,
        Task hold,
        int limit,
        FileTypeOptions fileTypes,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(answers);
        ArgumentNullException.ThrowIfNull(hold);

        IReadOnlyList<SearchResult> merged = [];
        foreach (var answer in answers)
        {
            // Rows not yet listed wait for a source still at work only until the hold ends.
            if (merged.Count > 0 && !answer.IsCompleted)
            {
                await Task.WhenAny(answer, hold).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (!answer.IsCompleted)
                {
                    yield return merged;
                }
            }

            var results = await answer.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            merged = ResultMerge.Append(merged, results, limit, fileTypes);
        }

        yield return merged;
    }
}
