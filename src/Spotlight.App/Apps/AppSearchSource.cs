using Spotlight.App.Options;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Apps;

/// <summary>Installed programs, cached and refreshed when stale.</summary>
internal sealed class AppSearchSource(Ranker ranker, UiOptions options, TimeProvider time) : ISearchSource
{
    private Task<IReadOnlyList<SearchItem>>? _apps;
    private DateTimeOffset _readAt;

    /// <summary>Starts a new read when the list is old; searches keep using the old one meanwhile.</summary>
    public void RefreshIfStale()
    {
        var now = time.GetUtcNow();
        if (_apps is null || _apps.IsFaulted)
        {
            _readAt = now;
            _apps = StaTask.Run(AppsFolder.Read);
        }
        else if (_apps.IsCompleted && now - _readAt >= options.AppRefreshAge)
        {
            _readAt = now;
            _ = ReplaceAsync();
        }
    }

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        if (_apps is null)
        {
            RefreshIfStale();
        }

        var apps = await _apps!.WaitAsync(cancellationToken);
        return ranker.Rank(apps, query, limit, time.GetUtcNow());
    }

    private async Task ReplaceAsync()
    {
        var fresh = StaTask.Run(AppsFolder.Read);
        await fresh.ContinueWith(
            _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        if (fresh.IsCompletedSuccessfully)
        {
            _apps = fresh;
        }
    }
}
