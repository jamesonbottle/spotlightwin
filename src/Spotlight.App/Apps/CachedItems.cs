using Spotlight.Core.Models;

namespace Spotlight.App.Apps;

/// <summary>A list read off the UI thread and read again once stale.</summary>
internal sealed class CachedItems(Func<IReadOnlyList<SearchItem>> read, TimeSpan refreshAge, TimeProvider time)
{
    private Task<IReadOnlyList<SearchItem>>? _items;
    private DateTimeOffset _readAt;

    /// <summary>Starts a new read when the list is old; callers keep using the old one meanwhile.</summary>
    public void RefreshIfStale()
    {
        var now = time.GetUtcNow();
        if (_items is null || _items.IsFaulted)
        {
            _readAt = now;
            _items = StaTask.Run(read);
        }
        else if (_items.IsCompleted && now - _readAt >= refreshAge)
        {
            _readAt = now;
            _ = ReplaceAsync();
        }
    }

    public Task<IReadOnlyList<SearchItem>> GetAsync(CancellationToken cancellationToken)
    {
        if (_items is null || _items.IsFaulted)
        {
            RefreshIfStale();
        }

        return _items!.WaitAsync(cancellationToken);
    }

    private async Task ReplaceAsync()
    {
        var fresh = StaTask.Run(read);
        await fresh.ContinueWith(
            _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        if (fresh.IsCompletedSuccessfully)
        {
            _items = fresh;
        }
    }
}
