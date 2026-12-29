using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking.Criteria;

namespace Spotlight.Core.Ranking;

/// <summary>Applies criteria in order until one tells two results apart.</summary>
public sealed class SortKey(IReadOnlyList<IRankingCriterion> criteria) : IComparer<SearchResult>
{
    public static SortKey CreateDefault() => new(
    [
        new CategoryCriterion(),
        new NoiseCriterion(),
        new MatchCriterion(),
        new FrecencyCriterion(),
        new NameLengthCriterion(),
        new PathDepthCriterion(),
        new PathCriterion(),
        new IdCriterion(),
    ]);

    /// <summary>
    /// Whether a file match could still rank above <paramref name="worst"/>, judged without its
    /// path. Assumes neither has launch history; lets an index skip building most paths.
    /// </summary>
    public static bool CouldOutrank(Category category, MatchKind match, int nameLength, in SearchResult worst)
    {
        if (category != worst.Item.Category)
        {
            return category < worst.Item.Category;
        }

        if (worst.IsNoisy)
        {
            return true;
        }

        return match != worst.Match ? match < worst.Match : nameLength <= worst.Item.Name.Length;
    }

    public int Compare(SearchResult x, SearchResult y)
    {
        foreach (var criterion in criteria)
        {
            var order = criterion.Compare(x, y);
            if (order != 0)
            {
                return order;
            }
        }

        return 0;
    }
}
