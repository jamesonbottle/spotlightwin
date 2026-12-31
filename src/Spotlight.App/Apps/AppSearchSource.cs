using Spotlight.App.Options;
using Spotlight.App.Settings;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Apps;

/// <summary>
/// Installed programs, with the program shortcuts while only apps are searched, or only those the user
/// keeps at hand. A query also matches the shell links.
/// </summary>
internal sealed class AppSearchSource(
    Ranker ranker,
    UserSettings settings,
    ShortcutOptions shortcuts,
    ShellLinkOptions shellLinks,
    UiOptions options,
    TimeProvider time)
    : ISearchSource, IBrowseSource
{
    private readonly CachedItems _installed = new(AppsFolder.Read, options.AppRefreshAge, time);
    private readonly CachedItems _all = new(
        () => AppList.WithShortcuts(AppsFolder.Read(), ShortcutFolders.Read(shortcuts)), options.AppRefreshAge, time);
    private readonly CachedItems _users =
        new(() => ShortcutFolders.ReadUserApps(shortcuts), options.AppRefreshAge, time);
    private readonly CachedItems _links = new(() => FindLinks(shellLinks), options.AppRefreshAge, time);

    private CachedItems Current =>
        settings.UserAppsOnly ? _users : settings.AppsOnly ? _all : _installed;

    public void RefreshIfStale()
    {
        Current.RefreshIfStale();
        _links.RefreshIfStale();
    }

    public async ValueTask<IReadOnlyList<SearchItem>> ListAsync(CancellationToken cancellationToken) =>
        await Current.GetAsync(cancellationToken);

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        var apps = await Current.GetAsync(cancellationToken);
        var links = ShellLinks.NotAmong(await _links.GetAsync(cancellationToken), apps);
        return ranker.Rank(apps.Concat(links), query, limit, time.GetUtcNow());
    }

    private static IReadOnlyList<SearchItem> FindLinks(ShellLinkOptions links) =>
        ShellLinks.Find(
            links,
            (string[])[Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows)],
            File.Exists);
}
