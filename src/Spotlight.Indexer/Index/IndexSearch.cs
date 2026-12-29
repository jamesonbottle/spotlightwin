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

        // A path query may match in the folders, so names cannot be skipped for it.
        var required = query.Contains(PathSeparator, StringComparison.Ordinal) ? 0 : CharacterMask.Of(query);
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
            var folders = new ConcurrentDictionary<ulong, Folder>();
            Parallel.ForEach(
                Partitioner.Create(0, records.Count),
                options,
                () => new TopN<SearchResult>(limit, order),
                (range, _, top) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    for (var slot = range.Item1; slot < range.Item2; slot++)
                    {
                        Consider(volume.Volume.Root, store, records, slot, query, required, folders, top);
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
        uint required,
        ConcurrentDictionary<ulong, Folder> folders,
        TopN<SearchResult> top)
    {
        ref readonly var record = ref records[slot];
        if (!CharacterMask.Covers(record.Characters, required) || record.IsRemoved || record.Id == record.ParentId)
        {
            return;
        }

        var name = records.NameOf(record);
        string? path = null;
        MatchKind match;
        var separator = query.LastIndexOf(PathSeparator);
        if (separator >= 0)
        {
            var folder = FolderOf(root, store, record.ParentId, query, folders);

            // A match lies inside the folder path, or ends in a name that starts with the last part.
            if (!folder.ContainsQuery
                && !(name.StartsWith(query.AsSpan(separator + 1), StringComparison.OrdinalIgnoreCase)
                    && folder.Path.AsSpan().TrimEnd(PathSeparator).EndsWith(
                        query.AsSpan(0, separator), StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            path = Join(folder.Path, name);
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

        path ??= Join(FolderOf(root, store, record.ParentId, query, folders).Path, name);
        var item = new SearchItem(path, name.ToString(), category, path);
        top.Add(new SearchResult(item, match, noise.IsNoisy(item), 0));
    }

    private static Folder FolderOf(
        string root, RecordStore store, ulong id, string query, ConcurrentDictionary<ulong, Folder> folders)
    {
        if (!folders.TryGetValue(id, out var folder))
        {
            var path = store.TryGet(id, out var record, out var name) && record.ParentId != id
                ? PathResolver.Resolve(store, root, record.ParentId, name)
                : root;
            folder = new Folder(path, path.Contains(query, StringComparison.OrdinalIgnoreCase));
            folders.TryAdd(id, folder);
        }

        return folder;
    }

    private static string Join(string folder, ReadOnlySpan<char> name) =>
        string.Concat(folder.AsSpan().TrimEnd(PathSeparator), [PathSeparator], name);

    private readonly record struct Folder(string Path, bool ContainsQuery);
}
