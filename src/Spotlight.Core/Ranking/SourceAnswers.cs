using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>
/// What each source last answered. While a source works on a new query, those of its rows that
/// still match stay listed, so they are not taken away and put back.
/// </summary>
public sealed class SourceAnswers(int sources, Ranker ranker, FileTypeOptions fileTypes)
{
    private readonly IReadOnlyList<SearchResult>[] _answers =
        [.. Enumerable.Repeat<IReadOnlyList<SearchResult>>([], sources)];

    public void Record(int source, IReadOnlyList<SearchResult> answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        _answers[source] = answer;
    }

    /// <summary>For when something else is listed, or what may be listed has changed.</summary>
    public void Forget() => Array.Fill(_answers, []);

    /// <summary>Adds below <paramref name="shown"/> what is kept of the sources still at work.</summary>
    /// <param name="shown">The results of the sources that have answered this query.</param>
    /// <param name="pending">The first source still at work.</param>
    public IReadOnlyList<SearchResult> Extend(
        IReadOnlyList<SearchResult> shown, int pending, string query, int limit, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(shown);

        for (var source = pending; source < _answers.Length; source++)
        {
            var earlier = _answers[source];
            var matching = ranker.Rank(
                earlier.Where(result => !result.Item.IsNotice).Select(result => result.Item), query, earlier.Count, now);
            // A notice answers no query, so it stays as it was.
            shown = ResultMerge.Append(
                shown, [.. matching, .. earlier.Where(result => result.Item.IsNotice)], limit, fileTypes);
        }

        return shown;
    }
}
