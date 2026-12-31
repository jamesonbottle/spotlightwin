using Spotlight.Core.Matching;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking;

/// <summary>Matches items against a query and returns the best, in order.</summary>
public sealed class Ranker(CategoryCatalog categories, NoiseFilter noise, Frecency frecency, IComparer<SearchResult> order)
{
    public IReadOnlyList<SearchResult> Rank(IEnumerable<SearchItem> items, string query, int limit, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(items);

        var top = new TopN<SearchResult>(limit, order);
        foreach (var item in items)
        {
            var allowSubsequence = categories[item.Category].AllowsSubsequence;
            var match = Matcher.Match(item.Name, item.Path, query, allowSubsequence);
            if (match != MatchKind.None)
            {
                top.Add(new SearchResult(item, match, noise.IsNoisy(item), frecency.Score(item.Id, now)));
            }
        }

        return top.ToSortedList();
    }
}
