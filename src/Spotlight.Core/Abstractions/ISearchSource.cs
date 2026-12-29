using Spotlight.Core.Models;

namespace Spotlight.Core.Abstractions;

/// <summary>A place results come from.</summary>
public interface ISearchSource
{
    /// <summary>At most <paramref name="limit"/> results, best first.</summary>
    ValueTask<IReadOnlyList<SearchResult>> SearchAsync(string query, int limit, CancellationToken cancellationToken);
}
