using Spotlight.App.Options;
using Spotlight.App.Settings;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;
using Windows.Win32;

namespace Spotlight.App.Apps;

/// <summary>
/// The user's library folders, wherever they have been moved to. As a source of their own, placed
/// before the file search, they rank above every other file and folder.
/// </summary>
internal sealed class LibraryFolderSource(Ranker ranker, UserSettings settings, UiOptions options, TimeProvider time)
    : ISearchSource
{
    private readonly CachedItems _folders = new(Read, options.AppRefreshAge, time);

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        // Folders are not apps.
        if (settings.AppsOnly)
        {
            return [];
        }

        _folders.RefreshIfStale();
        return ranker.Rank(await _folders.GetAsync(cancellationToken), query, limit, time.GetUtcNow());
    }

    private static List<SearchItem> Read()
    {
        string[] paths =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            KnownFolders.PathOf(PInvoke.FOLDERID_Downloads),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        ];
        // A folder moved to the root of a drive has no name to be found by.
        return paths
            .Where(path => Directory.Exists(path) && Path.GetFileName(path).Length > 0)
            .Select(path => new SearchItem(path, Path.GetFileName(path), Category.Folder, path))
            .ToList();
    }
}
