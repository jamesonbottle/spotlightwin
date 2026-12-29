using System.ComponentModel;
using Spotlight.Contracts;
using Spotlight.Indexer.Ntfs;

namespace Spotlight.Indexer.Index;

/// <summary>Owns the volume indexes and answers the app's questions about them.</summary>
public sealed class IndexService(
    IReadOnlyList<VolumeInfo> volumes, IndexSearch search, Action requestShutdown) : ISearchService
{
    private readonly VolumeIndex[] _indexes =
        [.. volumes.Where(volume => volume.IsNtfs).Select(volume => new VolumeIndex(volume))];

    private readonly List<string> _skipped = [.. volumes.Where(volume => !volume.IsNtfs).Select(volume => volume.Root)];

    private volatile bool _ready;

    /// <summary>Scans one volume at a time; searches see entries as they arrive.</summary>
    public Task RunAsync(CancellationToken cancellationToken) => Task.Run(
        () =>
        {
            foreach (var index in _indexes)
            {
                try
                {
                    using var handle = VolumeHandle.Open(index.Volume.Root);
                    index.Scan(handle, cancellationToken);
                }
                catch (Win32Exception)
                {
                    lock (_skipped)
                    {
                        _skipped.Add(index.Volume.Root);
                    }
                }
            }

            _ready = true;
        },
        cancellationToken);

    public Task<IReadOnlyList<FileHit>> SearchAsync(string query, int limit, CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<FileHit>>(
            () =>
            [
                .. search.Search(_indexes, query, limit, cancellationToken).Select(result => new FileHit(
                    result.Item.Path, result.Item.Name, result.Item.Category, result.Match, result.IsNoisy)),
            ],
            cancellationToken);

    public Task<IndexStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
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
}
