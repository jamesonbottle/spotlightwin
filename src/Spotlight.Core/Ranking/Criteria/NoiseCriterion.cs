using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Normal before noisy.</summary>
public sealed class NoiseCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        x.IsNoisy.CompareTo(y.IsNoisy);
}
