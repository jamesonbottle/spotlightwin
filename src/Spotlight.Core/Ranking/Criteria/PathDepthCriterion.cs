using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Shallower path first.</summary>
public sealed class PathDepthCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        x.Item.Path.AsSpan().Count('\\').CompareTo(y.Item.Path.AsSpan().Count('\\'));
}
