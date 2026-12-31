using System.ComponentModel;
using System.Diagnostics;
using Spotlight.Contracts;
using Spotlight.Core.Options;
using Spotlight.Indexer.Ntfs;

namespace Spotlight.Indexer.Index;

/// <summary>Owns the volume indexes and answers the app's questions about them.</summary>
public sealed class IndexService(
    IReadOnlyList<VolumeInfo> volumes,
    IndexSearch search,
    SnapshotStore snapshots,
    IndexOptions options,
    Action requestShutdown,
    TimeProvider time) : ISearchService
{
    private readonly VolumeIndex[] _indexes =
        [.. volumes.Where(volume => volume.IsNtfs).Select(volume => new VolumeIndex(volume))];

    private readonly List<string> _skipped = [.. volumes.Where(volume => !volume.IsNtfs).Select(volume => volume.Root)];

    private volatile bool _ready;
    private long _lastRequest = time.GetTimestamp();

    /// <summary>Time since the last request, or since the start.</summary>
    public TimeSpan IdleFor => time.GetElapsedTime(Interlocked.Read(ref _lastRequest));

    /// <summary>
    /// Fills the indexes, then follows the journals until cancelled and saves on the way out.
    /// Searches see entries as they arrive.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var volumeSyncs = new List<VolumeSync>();
        try
        {
            await Task.Run(
                () =>
                {
                    foreach (var index in _indexes)
                    {
                        var sync = new VolumeSync(index, snapshots);
                        if (Try(sync, () => sync.Start(cancellationToken)))
                        {
                            volumeSyncs.Add(sync);
                        }
                    }
                },
                cancellationToken).ConfigureAwait(false);
            _ready = true;
            await FollowAsync(volumeSyncs, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            foreach (var sync in volumeSyncs)
            {
                sync.Save();
                sync.Dispose();
            }
        }
    }

    public Task<IReadOnlyList<FileHit>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
    {
        Touch();
        return Task.Run<IReadOnlyList<FileHit>>(
            () =>
            [
                .. search.Search(_indexes, query, limit, cancellationToken).Select(result => new FileHit(
                    result.Item.Path, result.Item.Name, result.Item.Category, result.Match, result.IsNoisy)),
            ],
            cancellationToken);
    }

    public Task<IndexStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        Touch();
        string[] skipped;
        lock (_skipped)
        {
            skipped = [.. _skipped];
        }

        return Task.FromResult(new IndexStatus(
            Protocol.Version,
            _ready ? IndexState.Ready : IndexState.Indexing,
            _indexes.Sum(index => index.Records.Count),
            skipped));
    }

    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        requestShutdown();
        return Task.CompletedTask;
    }

    private void Touch() => Interlocked.Exchange(ref _lastRequest, time.GetTimestamp());

    private async Task FollowAsync(List<VolumeSync> volumeSyncs, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(options.JournalInterval);
        var sinceSave = Stopwatch.StartNew();
        Save(volumeSyncs);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            volumeSyncs.RemoveAll(sync => !Try(sync, () => sync.CatchUp(cancellationToken)));
            if (sinceSave.Elapsed >= options.SnapshotInterval)
            {
                Save(volumeSyncs);
                sinceSave.Restart();
            }
        }
    }

    private static void Save(List<VolumeSync> volumeSyncs)
    {
        foreach (var sync in volumeSyncs)
        {
            sync.Save();
        }
    }

    /// <summary>A volume that fails is closed and reported as skipped.</summary>
    private bool Try(VolumeSync sync, Action step)
    {
        try
        {
            step();
            return true;
        }
        catch (Win32Exception)
        {
            sync.Dispose();
            lock (_skipped)
            {
                _skipped.Add(sync.Index.Volume.Root);
            }

            return false;
        }
    }
}
