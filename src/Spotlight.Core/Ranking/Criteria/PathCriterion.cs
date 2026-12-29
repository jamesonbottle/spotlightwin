using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Path in ordinal order.</summary>
public sealed class PathCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        string.CompareOrdinal(x.Item.Path, y.Item.Path);
}
