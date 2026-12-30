using Spotlight.App.Options;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Apps;

/// <summary>Installed programs.</summary>
internal sealed class AppSearchSource(Ranker ranker, UiOptions options, TimeProvider time)
    : ISearchSource, IBrowseSource
{
    private readonly CachedItems _apps = new(AppsFolder.Read, options.AppRefreshAge, time);

    public void RefreshIfStale() => _apps.RefreshIfStale();

    public async ValueTask<IReadOnlyList<SearchItem>> ListAsync(CancellationToken cancellationToken) =>
        await _apps.GetAsync(cancellationToken);

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken) =>
        ranker.Rank(await _apps.GetAsync(cancellationToken), query, limit, time.GetUtcNow());
}
