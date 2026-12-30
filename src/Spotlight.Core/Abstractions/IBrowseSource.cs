using Spotlight.Core.Models;

namespace Spotlight.Core.Abstractions;

/// <summary>What is listed before anything is typed.</summary>
public interface IBrowseSource
{
    ValueTask<IReadOnlyList<SearchItem>> ListAsync(CancellationToken cancellationToken);
}
