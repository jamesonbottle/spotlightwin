using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking.Criteria;

/// <summary>Apps, then executables, folders and files.</summary>
public sealed class CategoryCriterion : IRankingCriterion
{
    public int Compare(in SearchResult x, in SearchResult y) =>
        x.Item.Category.CompareTo(y.Item.Category);
}
