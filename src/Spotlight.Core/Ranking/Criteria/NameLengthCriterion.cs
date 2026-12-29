using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Shorter name first.</summary>
public sealed class NameLengthCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        x.Item.Name.Length.CompareTo(y.Item.Name.Length);
}
