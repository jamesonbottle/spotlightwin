using System.Collections.Concurrent;
using Spotlight.Core;
using Spotlight.Core.Matching;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;

namespace Spotlight.Indexer.Index;

/// <summary>Finds the best files and folders across volumes, on all cores.</summary>
public sealed class IndexSearch(CategoryCatalog categories, NoiseFilter noise, IComparer<SearchResult> order)
{
    private const char PathSeparator = '\\';

    public IReadOnlyList<SearchResult> Search(
        IEnumerable<VolumeIndex> volumes, string query, int limit, CancellationToken cancellationToken)
    {
        var best = new TopN<SearchResult>(limit, order);
        if (query.Length == 0 || limit <= 0)
        {
            return best.ToSortedList();
        }

        var options = new ParallelOptions { CancellationToken = cancellationToken };
        foreach (var volume in volumes)
        {
            var store = volume.Records;
            var records = store.Read();
            if (records.Count == 0)
            {
                continue;
            }

            // Folder paths repeat across matches, so each is built once per query.
            var folders = new ConcurrentDictionary<ulong, string>();
            Parallel.ForEach(
                Partitioner.Create(0, records.Count),
                options,
                () => new TopN<SearchResult>(limit, order),
                (range, _, top) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    for (var slot = range.Item1; slot < range.Item2; slot++)
                    {
                        Consider(volume.Volume.Root, store, records, slot, query, folders, top);
                    }

                    return top;
                },
                top =>
                {
                    lock (best)
                    {
                        foreach (var result in top.ToSortedList())
                        {
                            best.Add(result);
                        }
                    }
                });
        }

        return best.ToSortedList();
    }

    private void Consider(
        string root,
        RecordStore store,
        RecordStore.Snapshot records,
        int slot,
        string query,
        ConcurrentDictionary<ulong, string> folders,
        TopN<SearchResult> top)
    {
        ref readonly var record = ref records[slot];
        if (record.IsRemoved || record.Id == record.ParentId)
        {
            return;
        }

        var name = records.NameOf(record);
        string? path = null;
        MatchKind match;
        if (query.Contains(PathSeparator, StringComparison.Ordinal))
        {
            path = PathOf(root, store, record.ParentId, name, folders);
            match = Matcher.Match(path, query, allowSubsequence: false);
        }
        else
        {
            match = Matcher.Match(name, query, allowSubsequence: false);
        }

        if (match == MatchKind.None)
        {
            return;
        }

        var category = categories.Classify(name, record.IsDirectory);
        if (top.TryPeekWorst(out var worst) && !SortKey.CouldOutrank(category, match, name.Length, worst))
        {
            return;
        }

        path ??= PathOf(root, store, record.ParentId, name, folders);
        var item = new SearchItem(path, name.ToString(), category, path);
        top.Add(new SearchResult(item, match, noise.IsNoisy(item), 0));
    }

    private static string PathOf(
        string root,
        RecordStore store,
        ulong parentId,
        ReadOnlySpan<char> name,
        ConcurrentDictionary<ulong, string> folders)
    {
        if (!folders.TryGetValue(parentId, out var folder))
        {
            folder = store.TryGet(parentId, out var parent, out var parentName) && parent.ParentId != parentId
                ? PathResolver.Resolve(store, root, parent.ParentId, parentName)
                : root;
            folders.TryAdd(parentId, folder);
        }

        return string.Concat(folder.AsSpan().TrimEnd(PathSeparator), [PathSeparator], name);
    }
}
