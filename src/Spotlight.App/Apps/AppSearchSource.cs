using Spotlight.App.Options;
using Spotlight.App.Settings;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Apps;

/// <summary>Installed programs, or only those the user keeps at hand.</summary>
internal sealed class AppSearchSource(
    Ranker ranker, UserSettings settings, ShortcutOptions shortcuts, UiOptions options, TimeProvider time)
    : ISearchSource, IBrowseSource
{
    private readonly CachedItems _installed = new(AppsFolder.Read, options.AppRefreshAge, time);
    private readonly CachedItems _users =
        new(() => ShortcutFolders.ReadUserApps(shortcuts), options.AppRefreshAge, time);

    private CachedItems Current => settings.UserAppsOnly ? _users : _installed;

    public void RefreshIfStale() => Current.RefreshIfStale();

    public async ValueTask<IReadOnlyList<SearchItem>> ListAsync(CancellationToken cancellationToken) =>
        await Current.GetAsync(cancellationToken);

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken) =>
        ranker.Rank(await Current.GetAsync(cancellationToken), query, limit, time.GetUtcNow());
}
