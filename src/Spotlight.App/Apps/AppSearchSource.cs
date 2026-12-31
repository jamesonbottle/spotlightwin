using Spotlight.App.Options;
using Spotlight.App.Settings;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Spotlight.Core.Settings;

namespace Spotlight.App.Apps;

/// <summary>
/// Installed programs, or every app while only apps are searched, or only those the user keeps at
/// hand and the packaged apps. The shell links are listed with every app, only matched by a query beside the installed
/// programs, and left out of the user's apps. The Windows tasks are only matched by a query, and left out of the
/// user's apps.
/// </summary>
internal sealed class AppSearchSource(
    Ranker ranker,
    UserSettings settings,
    ShortcutOptions shortcuts,
    ShellLinkOptions shellLinks,
    UiOptions options,
    Frecency frecency,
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

    private readonly CachedItems _tasks = new(ControlPanelTasks.Read, options.AppRefreshAge, time);

    private CachedItems Current =>
        settings.UserAppsOnly ? _users : settings.AppsOnly ? _all : _installed;

    public void RefreshIfStale()
    {
        Current.RefreshIfStale();
        _links.RefreshIfStale();
        _tasks.RefreshIfStale();
    }

    public async ValueTask<IReadOnlyList<SearchItem>> ListAsync(CancellationToken cancellationToken)
    {
        var source = Current;
        var apps = await source.GetAsync(cancellationToken);
        if (source == _users || settings.Tools == ToolList.Standard)
        {
            return apps;
        }

        var now = time.GetUtcNow();
        return ShellLinks.Listed(
            apps,
            await _links.GetAsync(cancellationToken),
            await _tasks.GetAsync(cancellationToken),
            settings.Tools,
            tool => frecency.Score(tool.Id, now) > 0);
    }

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        var source = Current;
        var apps = await source.GetAsync(cancellationToken);
        var links = source == _installed
            ? ShellLinks.NotAmong(await _links.GetAsync(cancellationToken), apps)
            : [];
        SearchItem[] listed = [.. apps, .. links];
        var tasks = source == _users
            ? []
            : ShellLinks.NotAmong(await _tasks.GetAsync(cancellationToken), listed);
        return ranker.Rank(listed.Concat(tasks), query, limit, time.GetUtcNow());
    }

    private static IReadOnlyList<SearchItem> FindLinks(ShellLinkOptions links) =>
        ShellLinks.Find(
            links,
            (string[])[Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows)],
            File.Exists);
}
