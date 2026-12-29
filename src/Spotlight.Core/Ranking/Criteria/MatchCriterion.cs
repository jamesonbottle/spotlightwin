using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Better match first.</summary>
public sealed class MatchCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        x.Match.CompareTo(y.Match);
}
