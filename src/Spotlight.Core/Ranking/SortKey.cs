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
    /// A caller that does not yet know the noise flag, the depth or the path passes the best case.
    /// </summary>
    public static bool CouldOutrank(
        Category category,
        bool isNoisy,
        MatchKind match,
        int nameLength,
        int depth,
        in SearchResult worst,
        ReadOnlySpan<char> path = default)
    {
        if (category != worst.Item.Category)
        {
            return category < worst.Item.Category;
        }

        if (isNoisy != worst.IsNoisy)
        {
            return !isNoisy;
        }

        if (match != worst.Match)
        {
            return match < worst.Match;
        }

        if (nameLength != worst.Item.Name.Length)
        {
            return nameLength < worst.Item.Name.Length;
        }

        var worstDepth = worst.Item.Path.AsSpan().Count('\\');
        return depth != worstDepth
            ? depth < worstDepth
            : path.IsEmpty || path.SequenceCompareTo(worst.Item.Path) < 0;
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
