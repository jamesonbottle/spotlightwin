using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Last resort, so items without a path still have a fixed order.</summary>
public sealed class IdCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        string.CompareOrdinal(x.Item.Id, y.Item.Id);
}
