using System.Runtime.CompilerServices;
using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>Merges the sources' results in rank order, giving each state of the list worth drawing.</summary>
public static class ProgressiveResults
{
    /// <param name="patience">
    /// How long the list is held back for all sources: drawn without the later ones, the rows they
    /// had listed leave for a frame. Null gives the whole list only.
    /// </param>
    public static async IAsyncEnumerable<IReadOnlyList<SearchResult>> MergeAsync(
        IReadOnlyList<Task<IReadOnlyList<SearchResult>>> sources,
        Task? patience,
        int limit,
        FileTypeOptions fileTypes,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (patience is not null)
        {
            await Task.WhenAny(Task.WhenAll(sources), patience);
        }

        IReadOnlyList<SearchResult> shown = [];
        for (var index = 0; index < sources.Count; index++)
        {
            var results = await sources[index];
            cancellationToken.ThrowIfCancellationRequested();
            shown = ResultMerge.Append(shown, results, limit, fileTypes);
            // A source that has already answered is merged before anything is drawn.
            if (index == sources.Count - 1
                || (patience is not null && shown.Count > 0 && !sources[index + 1].IsCompleted))
            {
                yield return shown;
            }
        }
    }
}
