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
/// Every app, shell links included, or only those the user keeps at hand and the packaged apps. The file
/// search adds files to either and takes nothing away. The Windows tasks are matched by a query, listed only
/// when chosen, and left out of the user's apps.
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
    private readonly CachedItems _all = new(
        () => AppList.All(AppsFolder.Read(), ShortcutFolders.Read(shortcuts), FindLinks(shellLinks)),
        options.AppRefreshAge,
        time);
    private readonly CachedItems _users =
        new(
            () => AppList.UserApps(AppsFolder.Read(), ShortcutFolders.ReadUserApps(shortcuts)),
            options.AppRefreshAge,
            time);
    private readonly CachedItems _tasks = new(ControlPanelTasks.Read, options.AppRefreshAge, time);

    private CachedItems Current => settings.UserAppsOnly ? _users : _all;

    public void RefreshIfStale()
    {
        Current.RefreshIfStale();
        _tasks.RefreshIfStale();
    }

    /// <summary>Everything a row can be made of under the present settings, for reading icons ahead.</summary>
    public async Task<IReadOnlyList<SearchItem>> EverythingAsync()
    {
        var source = Current;
        var apps = await source.GetAsync(CancellationToken.None);
        return source == _users
            ? apps
            : (SearchItem[])[.. apps, .. ShellLinks.NotAmong(await _tasks.GetAsync(CancellationToken.None), apps)];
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
            await _tasks.GetAsync(cancellationToken),
            settings.Tools,
            tool => frecency.Score(tool.Id, now) > 0);
    }

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        var source = Current;
        var apps = await source.GetAsync(cancellationToken);
        var tasks = source == _users
            ? []
            : ShellLinks.NotAmong(await _tasks.GetAsync(cancellationToken), apps);
        return ranker.Rank(apps.Concat(tasks), query, limit, time.GetUtcNow());
    }

    private static IReadOnlyList<SearchItem> FindLinks(ShellLinkOptions links) =>
        ShellLinks.Find(
            links,
            (string[])[Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows)],
            File.Exists);
}
