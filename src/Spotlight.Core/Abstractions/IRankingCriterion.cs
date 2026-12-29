using Spotlight.Core.Models;

namespace Spotlight.Core.Abstractions;

/// <summary>One step of the sort key.</summary>
public interface IRankingCriterion
{
    /// <summary>Negative when <paramref name="x"/> ranks above <paramref name="y"/>.</summary>
    int Compare(in SearchResult x, in SearchResult y);
}
