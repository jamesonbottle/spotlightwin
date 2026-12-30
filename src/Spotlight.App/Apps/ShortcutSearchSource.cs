using Spotlight.App.Options;
using Spotlight.App.Settings;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Apps;

/// <summary>Program shortcuts, listed only while the indexer is not used.</summary>
internal sealed class ShortcutSearchSource(
    Ranker ranker, UserSettings settings, ShortcutOptions shortcuts, UiOptions options, TimeProvider time)
    : ISearchSource
{
    private readonly CachedItems _items = new(() => ShortcutFolders.Read(shortcuts), options.AppRefreshAge, time);

    // With only user apps shown, the app source already lists these folders.
    private bool Applies => settings.AppsOnly && !settings.UserAppsOnly;

    public void RefreshIfStale()
    {
        if (Applies)
        {
            _items.RefreshIfStale();
        }
    }

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken) =>
        Applies
            ? ranker.Rank(await _items.GetAsync(cancellationToken), query, limit, time.GetUtcNow())
            : [];
}
