using Spotlight.App.Options;
using Spotlight.App.Settings;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Apps;

/// <summary>
/// Installed programs, or every app while only apps are searched, or only those the user keeps at
/// hand and the packaged apps. The shell links are listed with every app, only matched by a query beside the installed
/// programs, and left out of the user's apps.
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
        () => AppList.All(AppsFolder.Read(), ShortcutFolders.Read(shortcuts), FindLinks(shellLinks)),
        options.AppRefreshAge,
        time);
    private readonly CachedItems _users =
        new(
            () => AppList.UserApps(AppsFolder.Read(), ShortcutFolders.ReadUserApps(shortcuts)),
            options.AppRefreshAge,
            time);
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
        var source = Current;
        var apps = await source.GetAsync(cancellationToken);
        var links = source == _installed
            ? ShellLinks.NotAmong(await _links.GetAsync(cancellationToken), apps)
            : [];
        return ranker.Rank(apps.Concat(links), query, limit, time.GetUtcNow());
    }

    private static IReadOnlyList<SearchItem> FindLinks(ShellLinkOptions links) =>
        ShellLinks.Find(
            links,
            (string[])[Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows)],
            File.Exists);
}
