using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>More used first.</summary>
public sealed class FrecencyCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        y.Frecency.CompareTo(x.Frecency);
}
